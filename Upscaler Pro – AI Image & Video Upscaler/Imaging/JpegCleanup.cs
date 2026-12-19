using System;
using System.IO;
using System.Threading;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Imaging;

internal static class JpegCleanup
{
    // Inspect only baseline 8-bit luminance quantization. Skip unknown tables.
    internal static bool IsCoarse(Stream source)
    {
        long original = source.Position;
        try
        {
            source.Position = 0;
            if (source.ReadByte()!=255 || source.ReadByte()!=216) return false;
            while (source.Position < Math.Min(source.Length-5, 1048576))
            {
                if (source.ReadByte()!=255) return false;
                int marker = source.ReadByte();
                if (marker is 218 or 217) return false;
                int count = source.ReadByte()*256 + source.ReadByte();
                if (count < 2 || source.Position + count - 2 > source.Length) return false;
                long next = source.Position + count - 2;
                if (marker==219 && count>=67 && source.ReadByte()==0)
                    return source.ReadByte() >= 16;
                source.Position = next;
            }
            return false;
        }
        finally { source.Position = original; }
    }

    // Joint RGB range weights preserve high-contrast transitions. Give samples
    // across JPEG block boundaries extra weight to suppress discontinuities.
    internal static byte[] Filter(byte[] pixels, int width, int height, CancellationToken token)
    {
        var result = new byte[pixels.Length];
        for (int y=0;y<height;y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x=0;x<width;x++)
            {
                int k=(y*width+x)*4;
                double b=0,g=0,r=0,total=0;
                for (int j=Math.Max(y-1,0);j<=Math.Min(y+1,height-1);j++)
                for (int i=Math.Max(x-1,0);i<=Math.Min(x+1,width-1);i++)
                {
                    int q=(j*width+i)*4;
                    int db=pixels[q]-pixels[k], dg=pixels[q+1]-pixels[k+1], dr=pixels[q+2]-pixels[k+2];
                    double range=(db*db+dg*dg+dr*dr)/(3.0*38*38);
                    double weight=(i==x?2:1)*(j==y?2:1)/(1+range*range);
                    if(i/8!=x/8 || j/8!=y/8) weight*=1.6;
                    total+=weight;
                    b+=weight*pixels[q]; g+=weight*pixels[q+1]; r+=weight*pixels[q+2];
                }
                result[k]=(byte)Math.Round(b/total);
                result[k+1]=(byte)Math.Round(g/total);
                result[k+2]=(byte)Math.Round(r/total);
                result[k+3]=pixels[k+3];
            }
        }
        return result;
    }
}
