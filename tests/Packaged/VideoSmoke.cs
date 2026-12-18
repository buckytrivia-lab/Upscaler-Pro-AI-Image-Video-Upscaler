// Explicit opt-in Debug build only. Exercises live WinUI controls and production services.
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

public sealed partial class MainPage
{
    private string smokeLog="";
    private string dialogTitle="";
    private int dialogCount;
    private void Log(string message)=>File.AppendAllText(smokeLog,message+Environment.NewLine);

    partial void ObserveDialog(ContentDialog dialog)
    {
        dialog.Opened+=(_,_)=>{
            dialogTitle=dialog.Title.ToString()!;
            dialogCount++;
            Log($"Dialog {dialogTitle} · {dialog.ActualTheme} · {dialog.CloseButtonText}");
            DispatcherQueue.TryEnqueue(()=>dialog.Hide());
        };
    }

    partial void AttachSmoke() => Loaded+=Smoke;

    private async void Smoke(object sender,RoutedEventArgs args)
    {
        Loaded-=Smoke;
        try
        {
            var dir=new DirectoryInfo(AppContext.BaseDirectory);
            while(dir!=null && dir.GetFiles("*.slnx").Length==0) dir=dir.Parent;
            if(dir==null) return;
            string tests=Path.Combine(dir.FullName,"tests");
            string src=Path.Combine(tests,"Video","obj","PhaseF");
            string output=Directory.CreateDirectory(Path.Combine(tests,"Video","obj","smoke-"+Guid.NewGuid().ToString("N"))).FullName;
            smokeLog=Path.Combine(output,"checks.log");
            void Check(bool ok,string message)
            {
                if(!ok) throw new Exception(message);
                Log("PASS "+message);
            }
            async Task WaitFor(Func<bool> condition)
            {
                for(int i=0;i<300 && !condition();i++) await Task.Delay(100);
                Check(condition(),"Ready");
            }
            async Task Switch(bool video)
            {
                Nav.SelectedItem=Nav.MenuItems[video?1:0];
                await WaitFor(()=>page.Video==video && (!video || videoGpu));
            }
            var shell=(FrameworkElement)host.Content;
            shell.RequestedTheme=ElementTheme.Light;
            videos.Folder=output;
            images.Folder=Directory.CreateDirectory(Path.Combine(output,"images")).FullName;
            await Switch(true);
            Log(HardwareStatus.Text);
            Check(VideoModel.SelectedIndex==0 && Model.SelectedIndex==0,"Independent model defaults");
            Check(Formats.Visibility==Visibility.Visible,"Format guidance visible");
            await ShowNotice("Supported video input",Video.Media.Requirements);
            Check(dialogCount==1 && dialogTitle=="Supported video input","Compatibility dialog");
            dialogCount=0;
            Recursive.IsChecked=true;
            await Import(videos,[src]);
            Check(videos.Items.Count==3 && videos.Items.Count(j=>j.State==JobState.Waiting)==3 &&
                dialogTitle=="Video import summary" && dialogCount==1,"Recursive AVI, WMV and two same-name MP4s");
            string sample=Path.Combine(src,"pair.mp4");
            await Import(videos,[Path.Combine(src,".","PAIR.MP4")]);
            Check(dialogTitle=="Video already added" && videos.Items.Count==3,"Exact duplicate");
            shell.RequestedTheme=ElementTheme.Dark;
            await Import(videos,[Path.Combine(src,"missing.mp4")]);
            Check(dialogTitle=="Unable to open file","Missing file");
            ClearList(Clear,null!);
            await Import(videos,[Path.Combine(src,"pair.wmv")]);
            Check(dialogTitle=="Unsupported video" && videos.Items.Count==0,"VC-1 rejected before insertion");
            ClearList(Clear,null!);
            var data=new DataPackage();
            data.SetStorageItems(new IStorageItem[]{await StorageFile.GetFileFromPathAsync(sample),
                await StorageFolder.GetFolderFromPathAsync(Path.Combine(src,"nested"))});
            int before=dialogCount;
            await Import(videos,await DropPaths(data.GetView()));
            Check(dialogCount==before && videos.Items.Count==2 && Start.IsEnabled,"File + folder drop data, no success popup");
            videoGpu=false;
            Refresh();
            Check(!Start.IsEnabled,"No GPU disables start");
            UpdateHardware();
            await WaitFor(()=>videoGpu && Start.IsEnabled);
            var run=RunBatch();
            await Switch(false);
            string image=Path.Combine(tests,"Images","obj","Tiles","photo-128.png");
            await Import(images,[image]);
            await Import(images,[image]);
            Check(dialogTitle=="Image already added" && images.Items.Count==1,"Image duplicate");
            Check(!Start.IsEnabled && scheduler.Busy,"Shared scheduler");
            await run;
            foreach(var job in videos.Items) Log(job.Label+" "+job.Saved);
            Check(videos.Items.All(j=>j.Ready && !j.CanCompare && File.Exists(j.Saved)) &&
                videos.Items[0].Saved!=videos.Items[1].Saved,"Video batch, compare disabled, collision-safe names");
            await RunBatch();
            var imageJob=images.Items.Single();
            Check(imageJob.Ready && imageJob.CanCompare && File.Exists(imageJob.Saved),"Image AI export and comparison eligibility");
            var comparison=new ComparisonWindow(imageJob,ElementTheme.Dark);
            comparison.Activate();
            try {await comparison.LoadAsync(imageJob); Log("PASS image comparison load");}
            finally { comparison.Close(); }
            await Switch(true);
            ClearList(Clear,null!);
            await Import(videos,[sample]);
            VideoModel.SelectedIndex=1;
            ScaleClick(Scales.Children[1],null!);
            await WaitFor(()=>videoGpu);
            await RunBatch();
            var large=videos.Items.Single();
            Log(large.Label);
            Check(large.Ready && large.UpscaleResolution=="1920 × 1440","Large 3x");
            ClearList(Clear,null!);
            await Import(videos,[sample]);
            VideoModel.SelectedIndex=0;
            ScaleClick(Scales.Children[2],null!);
            await WaitFor(()=>videoGpu);
            await RunBatch();
            Check(videos.Items.Single().Ready && videos.Items.Single().UpscaleResolution=="2560 × 1920","Small 4x");
            ClearList(Clear,null!);
            await Import(videos,[sample]);
            var cancelled=RunBatch();
            await WaitFor(()=>videos.Items.Single().TilePercent>0 || !scheduler.Busy);
            scheduler.CancelCurrent();
            await cancelled;
            Check(videos.Items.Single().State==JobState.Cancelled && !Directory.EnumerateFiles(output,".upscale-*").Any(),"Cancel and cleanup");
            ClearList(Clear,null!);
            string modified=Path.Combine(output,"changed.mp4");
            File.Copy(sample,modified);
            string real=Path.Combine(tests,"Video","obj","flower.mp4");
            await Import(videos,[modified,real]);
            File.SetLastWriteTimeUtc(modified,DateTime.UtcNow.AddDays(-1));
            ScaleClick(Scales.Children[0],null!);
            await RunBatch();
            foreach(var current in videos.Items) Log(current.Label+" "+current.Saved);
            Check(videos.Items[0].State==JobState.Failed && videos.Items[1].Ready,"Changed source rejected, subsequent native motion export completed");
            string audio=Path.Combine(tests,"Video","obj","audio2");
            if(Directory.Exists(audio))
            {
                ClearList(Clear,null!);
                shell.RequestedTheme=ElementTheme.Default;
                await Import(videos,[audio]);
                Check(videos.Items.Count==5,"PCM AVI and AAC variants");
                await RunBatch();
                foreach(var item in videos.Items) Log(item.Label+" "+item.Saved);
                Check(videos.Items.All(j=>j.Ready),"Audio matrix AI exports");
            }
            var optional=Path.Combine(tests,"Video","obj","F2-inputs");
            if(Directory.Exists(optional))
            {
                ClearList(Clear,null!);
                await Import(videos,[optional]);
                Check(videos.Items.Count==2,"MP3 AVI and six-channel AAC accepted");
                await RunBatch();
                foreach(var item in videos.Items) Log(item.Label+" "+item.Saved);
                Check(videos.Items.All(j=>j.Ready),"MP3 and downmix exports");
            }
            Log("DONE");
        }
        catch(Exception ex)
        {
            if(smokeLog.Length>0) Log(ex.ToString());
        }
        finally {host.Close();}
    }
}
