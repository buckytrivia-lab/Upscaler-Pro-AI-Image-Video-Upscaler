using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Upscaler_Pro___AI_Image___Video_Upscaler.Video;

internal sealed record VideoInfo(int Width, int Height, long Rate, long Duration, bool Audio,
    string Codec, int Profile, int Interlace, string? Problem, string Container, string AudioCodec, int Hz, int Channels)
{
    internal string Description => $"Detected format: {Container}\nVideo codec: {Codec}\nAudio: " +
        (Audio ? $"{AudioCodec}, {Hz} Hz, {Channels} channel(s)" : "None");

    internal int OutputChannels => Channels == 6 ? 2 : Channels;
    internal double Fps => (Rate >> 32) / (double)(uint)Rate;
    internal string? ScaleIssue(int scale)
    {
        if (Problem != null) return Problem;
        long w = (long)Width * scale, h = (long)Height * scale;
        if (scale is < 2 or > 4 || Math.Max(w, h) > 3840 || Math.Min(w, h) > 2160 || (w | h) % 2 != 0)
            return "H.264 needs even dimensions within 3840 × 2160 or portrait equivalent. Choose another scale.";
        return null;
    }
}

internal sealed class MediaLifetime : IDisposable
{
    internal MediaLifetime() => Media.Check(Media.MFStartup());
    public void Dispose() => Media.Check(Media.MFShutdown());
}

internal sealed unsafe partial class Media
{
    private static Guid Attribute(nint p, Guid key)
    {
        Guid value;
        Check(((delegate* unmanaged<nint, Guid*, Guid*, int>)Slot(p, 10))(p, &key, &value));
        return value;
    }

    // A container may report mixed scan mode for progressive AVC. Only accept
    // frame-only 8-bit 4:2:0 SPS. Reject syntax that we cannot establish safely.
    private ref struct Bits(ReadOnlySpan<byte> source)
    {
        private readonly ReadOnlySpan<byte> payload = source;
        private int position;
        public int Bit()
        {
            if (position >= payload.Length * 8) throw new InvalidDataException("Truncated AVC sequence.");
            int pos = position++;
            return (payload[pos / 8] >> (7 - pos % 8)) & 1;
        }
        public int Code()
        {
            int zeros = 0;
            while (Bit() == 0) if (++zeros > 24) throw new InvalidDataException("Invalid AVC sequence.");
            int value = 1;
            while (zeros-- > 0) value = (value << 1) | Bit();
            return value - 1;
        }
    }

    private static int Profile(nint video, out bool frameOnly)
    {
        frameOnly = false;
        Guid key = new("3c036de7-3ad0-4c9e-9216-ee6d6ac21cb3");
        int bytes;
        byte* data = stackalloc byte[4096];
        if (((delegate* unmanaged<nint, Guid*, byte*, int, int*, int>)Slot(video, 15))(video, &key, data, 4096, &bytes) < 0) return 0;
        int start = -1;
        if (bytes >= 10 && data[0] == 1)
        {
            if ((data[5] & 31) != 1) return 0;
            start = 8;
            int length = data[6] * 256 + data[7];
            if (start + length > bytes) return 0;
            bytes = start + length;
        }
        else
        {
            for (int i = 2; i + 1 < bytes; i++)
            {
                if (data[i - 2] != 0 || data[i - 1] != 0 || data[i] != 1) continue;
                if (start >= 0) { bytes = i - 2; break; }
                if ((data[i + 1] & 31) == 7) start = i + 1;
            }
        }
        if (start < 0 || start + 4 >= bytes || (data[start] & 31) != 7) return 0;
        int profile = data[start + 1];
        if (profile is not (66 or 77 or 100)) return 0;
        int n = 0;
        for (int i = start + 4; i < bytes; i++)
        {
            if (data[i] == 3 && data[i - 1] == 0 && data[i - 2] == 0) continue;
            data[n++] = data[i];
        }
        var bits = new Bits(new ReadOnlySpan<byte>(data, n));
        bits.Code(); // sequence id
        if (profile == 100)
        {
            if (bits.Code() != 1 || bits.Code() != 0 || bits.Code() != 0) return 0;
            bits.Bit();
            if (bits.Bit() != 0) return 0; // custom scaling matrices
        }
        bits.Code();
        int order = bits.Code();
        if (order == 0) bits.Code();
        else if (order == 1)
        {
            bits.Bit(); bits.Code(); bits.Code();
            int offsets = bits.Code();
            if (offsets > 255) return 0;
            for (int i = 0; i < offsets; i++) bits.Code();
        }
        else if (order != 2) return 0;
        bits.Code(); bits.Bit(); bits.Code(); bits.Code();
        frameOnly = bits.Bit() == 1;
        return profile;
    }

    private static readonly System.Collections.Generic.HashSet<string> AudioFormats = ["AAC", "PCM", "MP3"];
    private const string VerifiedContainers = "MP4 / AVI";
    internal const string Summary = VerifiedContainers + " · Details";
    internal static string Requirements => VerifiedContainers + "\nMP4: H.264 video (Baseline, Main or High). AVI: uncompressed RGB24 video.\n\nUse progressive 8-bit SDR video with a constant frame rate, square pixels and no rotation. Windows must be able to decode the file.\n\nAudio is optional. Use one mono or stereo track at 44.1 or 48 kHz (" + string.Join(", ", AudioFormats) + "). Six-channel AAC is converted to stereo.";

    internal static string ContainerName(Stream file)
    {
        Span<byte> header = stackalloc byte[4096];
        var bytes = header[..file.ReadAtLeast(header, header.Length, false)];
        if (bytes.Length < 12) return "Unidentified";
        if (bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("AVI "u8)) return "AVI";
        if (bytes.StartsWith(new byte[] { 0x30,0x26,0xb2,0x75,0x8e,0x66,0xcf,0x11,0xa6,0xd9,0,0xaa,0,0x62,0xce,0x6c })) return "ASF (Windows Media)";
        if (bytes.StartsWith(new byte[] { 0x1a,0x45,0xdf,0xa3 }))
        {
            if (bytes.IndexOf("webm"u8) >= 0) return "WebM";
            if (bytes.IndexOf("matroska"u8) >= 0) return "Matroska";
            return "EBML";
        }
        if (!bytes[4..].StartsWith("ftyp"u8)) return "Unidentified";
        return System.Text.Encoding.ASCII.GetString(bytes[8..12]) switch
        {
            "qt  " => "QuickTime",
            "M4V " => "M4V",
            "isom" or "iso2" or "mp41" or "mp42" or "avc1" => "MP4 / ISO BMFF",
            _ => "ISO BMFF"
        };
    }

    internal static VideoInfo Inspect(string path)
    {
        using var lifetime = new MediaLifetime();
        using var media = new Media();
        if (!Path.IsPathFullyQualified(path)) throw new IOException("Choose a local file.");
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length == 0) throw new InvalidDataException("The file is empty.");
        Check(MFCreateSourceReaderFromURL(path, 0, out media.reader));
        nint r = media.reader;
        long duration = 0;
        Guid durationKey = new("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
        long* value = stackalloc long[3];
        new Span<long>(value, 3).Clear();
        if (((delegate* unmanaged<nint, int, Guid*, long*, int>)Slot(r, 12))(r, -1, &durationKey, value) >= 0)
        {
            if (*(ushort*)value == 21) duration = value[1];
            PropVariantClear((nint)value);
        }
        int w = 0, h = 0, videos = 0, audios = 0, profile = 0, interlace = 0;
        long rate = 0;
        string codec = "", audio = "None";
        int hz = 0, channels = 0;
        string? problem = null;
        Guid subKey = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        for (int index = 0; index < 3; index++)
        {
            nint type;
            int hr = ((delegate* unmanaged<nint, int, int, nint*, int>)Slot(r, 5))(r, index, 0, &type);
            if (hr == unchecked((int)0xC00D36B3)) break;
            Check(hr);
            try
            {
                Guid major = Attribute(type, new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"));
                Guid sub = Attribute(type, subKey);
                if (major == Sub("73647561"))
                {
                    audios++;
                    channels = Number(type, new("37e48bf5-645e-4c5b-89de-ada9e29b696a"), 0);
                    hz = Number(type, new("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), 0);
                    audio = sub == Sub("00001610") ? "AAC" : sub == Sub("00000055") ? "MP3" :
                        sub == Sub("00000001") ? "PCM" : sub == Sub("000000ff") ? "Raw AAC" : sub == Sub("00000161") ? "WMA2" :
                        sub == Sub("0000704f") ? "Opus" : "Unidentified";
                    if (!AudioFormats.Contains(audio)) problem ??= $"Unsupported audio codec ({audio}).";
                    else if (channels is not (1 or 2) && !(channels == 6 && audio == "AAC")) problem ??= "Use mono, stereo or six-channel AAC.";
                    else if (hz is not (44100 or 48000)) problem ??= $"Unsupported audio rate ({hz} Hz).";
                    continue;
                }
                if (major != Sub("73646976")) { problem ??= "Extra tracks are not supported."; continue; }
                if (++videos > 1) continue;
                long size = ReadPair(type, Size);
                w = checked((int)(size >> 32));
                h = checked((int)(size & uint.MaxValue));
                codec = sub == Sub("00000014") ? "RGB24" : System.Text.Encoding.ASCII.GetString(sub.ToByteArray(), 0, 4);
                if (System.Array.Exists(codec.ToCharArray(), c => !char.IsAsciiLetterOrDigit(c))) codec = "Unknown";
                Guid rateKey = Rate;
                if (((delegate* unmanaged<nint, Guid*, long*, int>)Slot(type, 8))(type, &rateKey, &rate) < 0)
                    problem = "Frame rate unavailable.";
                long aspect;
                Guid par = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
                if (((delegate* unmanaged<nint, Guid*, long*, int>)Slot(type, 8))(type, &par, &aspect) >= 0 && aspect >> 32 != (uint)aspect)
                    problem = "Non-square video pixels are unsupported.";
                profile = Profile(type, out bool frameOnly);
                interlace = Number(type, new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"), 0);
                if (codec == "VP90") codec = "VP9";
                if (codec == "VP80") codec = "VP8";
                if (codec == "RGB24") frameOnly = interlace == 2;
                else if (sub != Sub("34363248")) problem = $"Video codec {codec} is not validated for AI export.";
                else if (profile is not (66 or 77 or 100)) problem = "Unsupported or unknown H.264 profile or bit depth. Use 8-bit SDR.";
                if (!frameOnly || interlace is not (2 or 7)) problem ??= "Interlaced or unknown scan mode. Use progressive video.";
                if (Number(type, new("c380465d-2271-428c-9b83-ecea3b4a85c1"), 0) != 0)
                    problem = "Rotated video is unsupported.";
                if (Number(type, new("5fb0fce9-be5c-4935-a811-ec838f8eed93"), 0) is 15 or 16 ||
                   Number(type, new("dbfbe4d7-0740-4ee0-8192-850ab0e21935"), 0) == 9)
                    problem = "HDR or wide-gamut video is unsupported. Use SDR video.";
            }
            finally { Free(type); }
        }
        if (w < 1 || h < 1) throw new NotSupportedException("No readable video stream.");
        if (videos != 1 || audios > 1) problem = "Only one video and at most one audio track are supported.";
        if (duration <= 0 || rate >> 32 <= 0 || (uint)rate == 0) problem ??= "Missing duration or frame rate.";
        string container = ContainerName(file);
        if (codec == "RGB24" && container != "AVI") problem ??= "RGB24 is verified only in AVI.";
        return new(w, h, rate, duration, audios == 1, codec, profile, interlace, problem, container, audio, hz, channels);
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(nint value);
}
