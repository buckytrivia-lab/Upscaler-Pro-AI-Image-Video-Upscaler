// Explicit opt-in test build only. Exercises live WinUI controls and production services.
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Upscaler_Pro___AI_Image___Video_Upscaler;

public sealed partial class MainPage
{
    // Windows x64 test only. Read this process's handle table without opening other processes.
    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(nint process,int kind,nint data,int size,out int needed);
    [DllImport("ntdll.dll")]
    private static extern int NtQueryObject(nint handle,int kind,nint data,int size,out int needed);

    private static string HandleTypes()
    {
        const int bytes=1024*1024;
        var table=Marshal.AllocHGlobal(bytes);
        try
        {
            if(IntPtr.Size!=8 || NtQueryInformationProcess(-1,51,table,bytes,out _)!=0)
                return "snapshot unavailable";
            long count=Marshal.ReadInt64(table);
            if(count<0 || count>(bytes-4096-16)/40) return "snapshot overflow";
            var names=new System.Collections.Generic.Dictionary<int,string>();
            var info=table+bytes-4096;
            var types=new int[(int)count];
            for(int i=0;i<count;i++)
            {
                var entry=table+16+40*i;
                var type=types[i]=Marshal.ReadInt32(entry,28);
                if(!names.ContainsKey(type) && NtQueryObject(Marshal.ReadIntPtr(entry),2,info,4096,out _)==0)
                    names[type]=Marshal.PtrToStringUni(Marshal.ReadIntPtr(info,8),Marshal.ReadInt16(info)/2)!;
            }
            return string.Join(" ",types.GroupBy(t=>t).OrderByDescending(g=>g.Count())
                .Select(g=>$"{(names.TryGetValue(g.Key,out var name)?name:g.Key.ToString())}={g.Count()}"));
        }
        finally {Marshal.FreeHGlobal(table);}
    }
    private string smokeLog="";
    private string dialogTitle="";
    private int dialogCount;
    private readonly object logLock=new();
    private long lastActivity;
    private bool rapid;
    private void Log(string message)
    {
        lock(logLock)
        {
            System.Threading.Interlocked.Exchange(ref lastActivity,Environment.TickCount64);
            File.AppendAllText(smokeLog,$"{DateTime.UtcNow:HH:mm:ss.fff} {message}"+Environment.NewLine);
        }
    }
    private void Watch(object? unused)
    {
        var gap=Environment.TickCount64-System.Threading.Interlocked.Read(ref lastActivity);
        if(gap<15000) return;
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        lock(logLock)
            File.AppendAllText(smokeLog,$"STALL {gap}ms threads={process.Threads.Count} handles={process.HandleCount} CPU={process.TotalProcessorTime}"+Environment.NewLine);
        // Only the opt-in test process, never a normal application instance.
        if(gap>45000) Environment.Exit(124);
    }

    partial void ObserveDialog(ContentDialog dialog)
    {
        dialog.Opened+=(_,_)=>{
            dialogTitle=dialog.Title.ToString()!;
            dialogCount++;
            Log($"Dialog {dialogTitle} · {dialog.ActualTheme} · {dialog.CloseButtonText}");
            if(dialog.Content is ScrollViewer { Content: TextBlock body } &&
                body.Text.StartsWith("motion.mp4",StringComparison.OrdinalIgnoreCase))
                Log(body.Text.Split("\n\n")[0]);
            DispatcherQueue.TryEnqueue(async ()=>{
                if(!rapid) await Task.Delay(400);
                var button=FindButton(dialog,"Close");
                Log("Close brush "+(button?.Background as Microsoft.UI.Xaml.Media.SolidColorBrush)?.Color);
                dialog.Hide();
            });
        };
    }

    private static Button? FindButton(DependencyObject root,string label)
    {
        if(root is Button b && b.Content?.ToString()==label) return b;
        for(int i=0;i<Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);i++)
            if(FindButton(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root,i),label) is Button child) return child;
        return null;
    }

    private static async Task Capture(FrameworkElement shell,string file)
    {
        await Task.Delay(450);
        var bitmap=new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
        await bitmap.RenderAsync(shell);
        var pixels=await bitmap.GetPixelsAsync();
        using var stream=File.Open(file,FileMode.CreateNew).AsRandomAccessStream();
        var encoder=await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId,stream);
        encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
            (uint)bitmap.PixelWidth,(uint)bitmap.PixelHeight,96,96,System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.ToArray(pixels));
        await encoder.FlushAsync();
    }

    partial void AttachSmoke() => Loaded+=Smoke;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool PostMessageW(nint window,uint message,nuint wParam,nint lParam);

    private async void Smoke(object sender,RoutedEventArgs args)
    {
        Loaded-=Smoke;
        bool nativeClose=false;
        try
        {
            var dir=new DirectoryInfo(AppContext.BaseDirectory);
            while(dir!=null && dir.GetFiles("*.slnx").Length==0) dir=dir.Parent;
            if(dir==null) return;
            string tests=Path.Combine(dir.FullName,"tests");
            string src=Path.Combine(tests,"Video","obj","PhaseF");
            string output=Directory.CreateDirectory(Path.Combine(tests,"Video","obj","smoke-"+Guid.NewGuid().ToString("N"))).FullName;
            smokeLog=Path.Combine(output,"checks.log");
            Log($"PID {Environment.ProcessId}");
            using var watchdog=new System.Threading.Timer(Watch,null,5000,5000);
            Application.Current.UnhandledException+=(_,e)=>Log($"Unhandled {e.Message} {e.Exception}");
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
            var shutdown=Path.Combine(tests,"Video","obj","G");
            if(File.Exists(Path.Combine(shutdown,"window-control.flag")))
            {
                bool detach=File.Exists(Path.Combine(shutdown,"detach.flag"));
                for(int i=1;i<=60;i++)
                {
                    var window=new Window { Content=new Grid(), Title="WinUI lifecycle test" };
                    window.Activate();
                    await Task.Delay(250);
                    if(detach) window.Content=null;
                    window.Close();
                    if(i%10==0)
                    {
                        await Task.Delay(2000);
                        Log($"Empty window {i} {HandleTypes()}");
                    }
                }
                await Task.Delay(8000);
                Log("Idle "+HandleTypes());
                if(detach)
                {
                    for(int i=1;i<=40;i++)
                    {
                        using var player=new Windows.Media.Playback.MediaPlayer();
                        player.CommandManager.IsEnabled=false;
                        if(i%10==0) Log($"Player {i} {HandleTypes()}");
                    }
                    await Task.Delay(8000);
                    Log("Player idle "+HandleTypes());
                }
                Log("DONE");
                return;
            }
            if(File.Exists(Path.Combine(shutdown,"shutdown-only.flag")))
            {
                var source=new FileInfo(Path.Combine(shutdown,"motion.mp4"));
                var clip=Video.Media.Inspect(source.FullName);
                var job=new MediaJob(source,(uint)clip.Width,(uint)clip.Height,clip)
                {
                    Result=new(Path.Combine(shutdown,"motion-Fast.mp4"),1708,960,"QuickSRNetSmall")
                };
                job.OutputRevision=File.GetLastWriteTimeUtc(job.Saved).Ticks;
                job.Update(JobState.Completed,"Completed");
                var button=new Button {DataContext=job};
                Compare(button,null!);
                await WaitFor(()=>comparisons.ContainsKey(job));
                comparisons[job].Closed+=(_,_)=>Log("PASS closed with host");
                await Task.Delay(1500);
                Log("Closing host");
                return;
            }
            var shell=(FrameworkElement)host.Content;
            if(File.Exists(Path.Combine(shutdown,"theme.flag")))
            {
                var previous=host.Preferences;
                host.TestDialog=(d,t,p)=>{t.SelectedIndex=1; p.Text=output;};
                var cancel=host.SettingsAsync();
                await WaitFor(()=>host.TestSettings?.ActualTheme==ElementTheme.Light);
                Check(shell.ActualTheme==ElementTheme.Light,"Light preview");
                host.TestSettings!.Hide();
                await cancel;
                Check(host.Preferences==previous && shell.RequestedTheme==(ElementTheme)previous.Theme,"Cancel restores theme");
                host.TestDialog=(d,t,p)=>{t.SelectedIndex=2;p.Text=output;};
                var save=host.SettingsAsync();
                await WaitFor(()=>host.TestSettings?.ActualTheme==ElementTheme.Dark);
                await Task.Delay(500);
                var primary=FindButton(host.TestSettings!,"Save") ?? throw new Exception("Save missing");
                Log("Save brush "+(primary.Background as Microsoft.UI.Xaml.Media.SolidColorBrush)?.Color);
                new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(primary).Invoke();
                Check(await save && host.Preferences.Theme==2,"Saved dark");
                Log("DONE");
                return;
            }
            rapid=File.Exists(Path.Combine(shutdown,"rapid.flag"));
            bool endurance=File.Exists(Path.Combine(shutdown,"endurance.flag"));
            if(endurance)
            {
                Check(shell.RequestedTheme==ElementTheme.Dark && Directory.Exists(host.Preferences.Folder),"Dark restart and folder");
                shell.RequestedTheme=ElementTheme.Default;
                if(!rapid) await Task.Delay(400);
                Log($"System resolves {shell.ActualTheme} scale {XamlRoot.RasterizationScale}");
            }
            shell.RequestedTheme=ElementTheme.Light;
            videos.Folder=output;
            images.Folder=Directory.CreateDirectory(Path.Combine(output,"images")).FullName;
            await Switch(true);
            Log(HardwareStatus.Text);
            Check(VideoModel.SelectedIndex==0 && Model.SelectedIndex==0,"Independent model defaults");
            Check((string)((ComboBoxItem)Model.SelectedItem).Content=="Enhanced Quality" &&
                (string)((ComboBoxItem)VideoModel.SelectedItem).Content=="Fast Upscale" &&
                ToolTipService.GetToolTip(Model) is string && ToolTipService.GetToolTip(VideoModel) is string,"Consumer names and help");
            if(endurance) await Capture(shell,Path.Combine(output,"Light.png"));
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
            Check(videos.Items.All(j=>!j.CanCompare),"Waiting comparison disabled");
            var run=RunBatch();
            PauseClick(Pause,null!);
            await Switch(false);
            string image=Path.Combine(tests,"Images","obj","Tiles","photo-128.png");
            await Import(images,[image]);
            await Import(images,[image]);
            Check(dialogTitle=="Image already added" && images.Items.Count==1,"Image duplicate");
            Check(!Start.IsEnabled && scheduler.Busy,"Shared scheduler");
            await run;
            Check(videos.Items[0].Ready && videos.Items[1].State==JobState.Waiting,"Pause after current");
            await Switch(true);
            await RunBatch();
            await Switch(false);
            foreach(var job in videos.Items) Log(job.Label+" "+Path.GetFileName(job.Saved));
            Check(videos.Items.All(j=>j.Ready && j.CanCompare && File.Exists(j.Saved)) &&
                videos.Items[0].Saved!=videos.Items[1].Saved,"Video batch, compare enabled, collision-safe names");
            var first=videos.Items[0];
            Check(first.Label.Contains("Fast Upscale"),"Video completion label");
            string moved=first.Saved+".hidden";
            File.Move(first.Saved,moved);
            try {await first.CheckOutputAsync();Check(!first.CanCompare,"Missing export disabled");}
            finally {File.Move(moved,first.Saved);}
            await first.CheckOutputAsync();
            Check(first.CanCompare,"Restored export");
            var imageRun=RunBatch();
            await ComparisonWindow.Exercise(first,Log,false,ElementTheme.Light);
            await imageRun;
            var imageJob=images.Items.Single();
            Check(imageJob.Ready && imageJob.CanCompare && File.Exists(imageJob.Saved),"Image AI export and comparison eligibility");
            Check(imageJob.Label.Contains("Enhanced Quality"),"Image completion label");
            if(endurance) await Capture(shell,Path.Combine(output,"Dark.png"));
            var comparison=new ComparisonWindow(imageJob,ElementTheme.Dark);
            comparison.Activate();
            try {await comparison.LoadAsync(imageJob); Log("PASS image comparison load");}
            finally { comparison.Close(); }
            var obj=Path.Combine(tests,"Video","obj");
            var g=Path.Combine(obj,"G");
            if(endurance)
            {
                bool extended=File.Exists(Path.Combine(g,"extended.flag"));
                if(File.Exists(Path.Combine(g,"cancel-import.flag")))
                {
                    await Switch(true);
                    ClearList(Clear,null!);
                    for(int i=0;i<5;i++)
                    {
                        var pending=Import(videos,[Path.Combine(g,"motion.mp4")]);
                        await Task.Delay(100);
                        Check(videos.Import!=null,"Import active");
                        StopAdding(Clear,null!);
                        await Switch(false);
                        await pending;
                        Check(videos.Import==null && videos.Items.Count==0,"Cancelled import on inactive workspace");
                        await Switch(true);
                    }
                    await Switch(false);
                }
                for(int pass=0;pass<(extended?20:3);pass++)
                {
                    rapid=pass!=1;
                    Log($"Import pass {pass}, rapid={rapid}");
                    ClearList(Clear,null!);
                    await Import(images,[image,image,Path.Combine(src,"missing.png")]);
                    Check(images.Items.Count==1 && dialogTitle=="Image import summary","Filtered mixed image selection");
                    await Switch(true);
                    ClearList(Clear,null!);
                    await Import(videos,[sample,sample,Path.Combine(src,"pair.wmv")]);
                    Check(videos.Items.Count==1 && dialogTitle=="Video import summary","Filtered mixed video selection");
                    await Switch(false);
                    if(extended) { await Switch(true); await Switch(false); }
                }
                rapid=false;
                Model.SelectedIndex=1;
                await RunBatch();
                Check(images.Items.Single().Ready && images.Items.Single().Label.Contains("Fast Upscale"),"Fast image export");
                await Switch(true);
                VideoModel.SelectedIndex=1;
                await WaitFor(()=>videoGpu);
                await RunBatch();
                Check(videos.Items.Single().Ready && videos.Items.Single().Label.Contains("Enhanced Quality"),"Quality video export");
                var source=new FileInfo(Path.Combine(g,"motion.mp4"));
                var clip=Video.Media.Inspect(source.FullName);
                var j=new MediaJob(source,(uint)clip.Width,(uint)clip.Height,clip)
                {
                    Result=new(Path.Combine(g,"motion-Fast.mp4"),1708,960,"QuickSRNetSmall")
                };
                using var process=System.Diagnostics.Process.GetCurrentProcess();
                void Sample(string stage)
                {
                    process.Refresh();
                    Log($"{stage} privateMiB={process.PrivateMemorySize64/1048576} handles={process.HandleCount} threads={process.Threads.Count}");
                    if(extended) Log(HandleTypes());
                }
                foreach(var pendingJob in new[]{imageJob,j})
                {
                    var pendingWindow=new ComparisonWindow(pendingJob,ElementTheme.Dark);
                    pendingWindow.Activate();
                    var loading=pendingWindow.LoadAsync(pendingJob);
                    pendingWindow.Close();
                    await loading;
                    Check(pendingWindow.Released,"Close during asynchronous open");
                }
                if(!File.Exists(Path.Combine(g,"shutdown-check.flag")))
                {
                    ComparisonWindow.Trace=Log;
                    int pairs=extended?100:25;
                    if(extended && File.Exists(Path.Combine(g,"short.flag"))) pairs=25;
                    for(int pair=1;pair<=pairs;pair++)
                    {
                        await ComparisonWindow.CloseTest(j,Log);
                        if(extended && pair>3 && pair%5!=0) continue;
                        await Task.Delay(2000);
                        using(var f=File.Open(j.Source,FileMode.Open,FileAccess.Read,FileShare.None)){}
                        using(var f=File.Open(j.Saved,FileMode.Open,FileAccess.Read,FileShare.None)){}
                        Sample(pair<=3?$"Warm {pair*2}":$"Settled {pair*2}");
                    }
                    await Task.Delay(8000);
                    Sample("Idle");
                    if(pairs>25)
                        for(int tick=1;tick<=6;tick++)
                        {
                            await Task.Delay(8000);
                            Sample($"Natural idle {8+tick*8}");
                        }
                    GC.Collect();
                    await Task.Run(GC.WaitForPendingFinalizers);
                    GC.Collect();
                    await Task.Delay(3000);
                    Sample("Collected");
                    Log($"Comparison objects alive after collection: {ComparisonWindow.Observed.Count(w=>w.IsAlive)} of {ComparisonWindow.Observed.Count}");
                    for(int tick=0;tick<3;tick++)
                    {
                        await Task.Delay(8000);
                        Sample($"Quiet {(tick+1)*8}");
                    }
                    ComparisonWindow.Trace=null;
                }
                Log("Importing motion for cancellation");
                ClearList(Clear,null!);
                await Import(videos,[source.FullName]);
                if(videos.Items.Count!=1)
                {
                    // Capture the native failure independently of the import dialog.
                    await Task.Run(()=>Video.VideoProcessor.ValidateImport(source.FullName,clip,default));
                    throw new Exception("Motion import rejected, independent validation passed: "+dialogTitle);
                }
                var motion=videos.Items.Single();
                Log($"Motion {motion.State} GPU={videoGpu} start={Start.IsEnabled}");
                var startup=System.Diagnostics.Stopwatch.StartNew();
                var shutdownBatch=RunBatch();
                long previousTick=0, longestInterval=0;
                for(int i=0;i<300 && !shutdownBatch.IsCompleted && motion.TilePercent<=0;i++)
                {
                    if(i%40==0) Log($"Waiting for frames {motion.State} {motion.Label}");
                    await Task.Delay(100);
                    var now=startup.ElapsedMilliseconds;
                    longestInterval=Math.Max(longestInterval,now-previousTick);
                    previousTick=now;
                }
                Log($"Progress check after {startup.ElapsedMilliseconds}ms, max dispatcher poll interval {longestInterval}ms, busy={scheduler.Busy}, {motion.State} {motion.Label}");
                if(!scheduler.Busy || motion.TilePercent<=0)
                {
                    Log($"No frame progress {motion.State} {motion.Label}");
                    scheduler.CancelCurrent();
                    await shutdownBatch;
                    throw new Exception("Motion export did not start");
                }
                await ComparisonWindow.CloseTest(j,Log);
                Check(scheduler.Busy,"Playback during export");
                var lastWindow=new ComparisonWindow(j,ElementTheme.Dark);
                comparisons.Add(j,lastWindow);
                lastWindow.Activate();
                await lastWindow.LoadAsync(j);
                host.Closed+=(_,_)=>Log($"Closed busy={scheduler.Busy} comparisons={comparisons.Count} state={videos.Items.Single().State}");
                nativeClose=PostMessageW(WinRT.Interop.WindowNative.GetWindowHandle(host),0x10,0,0);
                Check(nativeClose,"Native shutdown during processing");
                await shutdownBatch;
                await WaitFor(()=>!scheduler.Busy && comparisons.Count==0 && motion.State==JobState.Cancelled);
                Log("DONE");
                return;
            }
            if(File.Exists(Path.Combine(g,"run-comparison.flag")))
            {
                bool motionDone=false;
                foreach(var name in new[]{"640","960","1920","motion","motion","motion","motion","motion","motion"})
                {
                    var file=new FileInfo(Path.Combine(g,name+".mp4"));
                    var saved=Path.Combine(g,name+"-Fast.mp4");
                    var clip=Video.Media.Inspect(file.FullName);
                    var result=Video.Media.Inspect(saved);
                    var j=new MediaJob(file,(uint)clip.Width,(uint)clip.Height,clip)
                    {
                        Result=new(saved,(uint)result.Width,(uint)result.Height,"QuickSRNetSmall"),
                        OutputRevision=File.GetLastWriteTimeUtc(saved).Ticks
                    };
                    j.Update(JobState.Completed,"Completed");
                    await j.CheckOutputAsync();
                    Check(j.CanCompare,"Matched "+name);
                    await ComparisonWindow.Exercise(j,Log,name=="motion" && !motionDone,ElementTheme.Dark);
                    if(name=="motion") motionDone=true;
                    await Task.Delay(600);
                    using(var f=File.Open(j.Source,FileMode.Open,FileAccess.Read,FileShare.None)){}
                    using(var f=File.Open(j.Saved,FileMode.Open,FileAccess.Read,FileShare.None)){}
                    Log("PASS media handles released");
                    using var process=System.Diagnostics.Process.GetCurrentProcess();
                    Log($"Private MB {process.PrivateMemorySize64/1048576} handles {process.HandleCount}");
                }
                var source=Path.Combine(g,"motion.mp4");
                var metadata=Video.Media.Inspect(source);
                string copy=Path.Combine(output,"test-source.mp4");
                File.Copy(source,copy);
                var testJob=new MediaJob(new FileInfo(copy),(uint)metadata.Width,(uint)metadata.Height,metadata)
                {
                    Result=new(Path.Combine(g,"motion-Fast.mp4"),1708,960,"QuickSRNetSmall")
                };
                testJob.OutputRevision=File.GetLastWriteTimeUtc(testJob.Saved).Ticks;
                testJob.Update(JobState.Completed,"Completed");
                File.Move(copy,copy+".away");
                try {await testJob.CheckOutputAsync(); Check(!testJob.CanCompare,"Missing original");}
                finally {File.Move(copy+".away",copy);}
                await testJob.CheckOutputAsync();
                Check(testJob.CanCompare,"Original restored");
                await ComparisonWindow.CloseTest(testJob,Log);
                var last=new ComparisonWindow(testJob,ElementTheme.Dark);
                comparisons.Add(testJob,last);
                last.Activate();
                await last.LoadAsync(testJob);
                await Switch(true);
                ClearList(Clear,null!);
                await Import(videos,[source]);
                var active=RunBatch();
                await WaitFor(()=>scheduler.Busy && videos.Items.Single().TilePercent>0);
                host.Closed+=(_,_)=>Log($"Closed busy={scheduler.Busy} comparisons={comparisons.Count} state={videos.Items.Single().State}");
                nativeClose=PostMessageW(WinRT.Interop.WindowNative.GetWindowHandle(host),0x10,0,0);
                Check(nativeClose,"Close requested during active export with comparison");
                await active;
                Log("DONE");
                return;
            }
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
        finally {if(!nativeClose) host.Close();}
    }
}

public sealed partial class ComparisonWindow
{
    internal bool Released=>disposed && primary==null && secondary==null && monitor==null &&
        inputSource==null && outputSource==null && timeline==null;
    internal static readonly System.Collections.Generic.List<WeakReference> Observed=new();
    internal static Action<string>? Trace;
    partial void TraceStage(string stage)=>Trace?.Invoke(stage);

    private async Task WaitForPlayback(Action<string> log)
    {
        var start=Environment.TickCount64;
        while(!disposed && timeline!=null && timeline.Position.TotalMilliseconds<50)
        {
            if(Environment.TickCount64-start>=5000)
                throw new TimeoutException($"Playback did not advance: clock={timeline.State}, players={primary?.PlaybackSession.PlaybackState}/{secondary?.PlaybackSession.PlaybackState}, buffering={bufferPause}, play={resume}, seek={pending}");
            await Task.Delay(25);
        }
        if(disposed || timeline==null) throw new Exception("Playback closed during startup");
        log($"Clock advanced after {Environment.TickCount64-start}ms");
    }

    internal static async Task CloseTest(MediaJob job,Action<string> log)
    {
        for(int i=0;i<2;i++)
        {
            log("Construct comparison");
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var w=new ComparisonWindow(job,ElementTheme.Dark);
            if(Trace!=null) Observed.Add(new WeakReference(w));
            w.Activate();
            try
            {
                log("Load media");
                await w.LoadAsync(job);
                for(int k=0;k<100 && !w.PlayButton.IsEnabled;k++) await Task.Delay(100);
                if(!w.PlayButton.IsEnabled) throw new Exception("Not ready");
                log("Start playback");
                w.TogglePlayback(w,null!);
                await w.WaitForPlayback(log);
                await Task.Delay(150);
                log($"Playing {watch.ElapsedMilliseconds}ms");
                watch.Restart();
                if(i==1) w.Seek.Value=12;
            }
            finally
            {
                log("Close requested");
                w.Close();
                log($"Closed {(i==1?"seeking":"playing")} {watch.ElapsedMilliseconds}ms");
            }
            var drain=System.Diagnostics.Stopwatch.StartNew();
            await PendingRelease.WaitAsync(TimeSpan.FromSeconds(5));
            log($"Drained {drain.ElapsedMilliseconds}ms");
            if(!w.Released) throw new Exception("Players not released");
        }
        log("PASS close playing and pending seek");
    }

    internal static async Task Exercise(MediaJob job,Action<string> log,bool sustained,ElementTheme theme)
    {
        var w=new ComparisonWindow(job,theme);
        w.Activate();
        var sw=System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await w.LoadAsync(job);
            for(int i=0;i<170 && !w.PlayButton.IsEnabled && !w.disposed;i++) await Task.Delay(100);
            if(!w.PlayButton.IsEnabled || !w.SideBySide) throw new Exception("Open failed "+w.PlaybackStatus.Text);
            log($"Opened {job.Name} {theme} {sw.ElapsedMilliseconds}ms duration={w.Seek.Maximum} audioMuted={w.primary!.IsMuted}/{w.secondary!.IsMuted}");
            w.TogglePlayback(w,null!);
            await w.WaitForPlayback(log);
            double peak=0;
            for(int i=0;i<(sustained?120:3);i++)
            {
                await Task.Delay(100);
                if(i==1) w.Mode.SelectedIndex=0;
                w.Split.Value=10+i%80;
                var a=w.primary.PlaybackSession.Position;
                var b=w.secondary.PlaybackSession.Position;
                peak=Math.Max(peak,Math.Abs((a-b).TotalMilliseconds));
                if(i%20==2) log($"clock {w.timeline!.Position.TotalSeconds:F3} sessions {a.TotalSeconds:F3}/{b.TotalSeconds:F3} state {w.timeline.State}");
            }
            log($"Peak {peak:F3}ms");
            if(peak>80 || w.timeline!.Position.TotalSeconds<.05 || !w.secondary!.IsMuted ||
                w.Mute.IsEnabled!=job.Clip!.Audio) throw new Exception("Transport validation failed");
            if(w.resume) w.TogglePlayback(w,null!);
            w.Actual(w,null!);
            w.Detail.IsChecked=true;
            w.Inspect(w,null!);
            w.dx=24;w.dy=12;w.Draw();
            w.Fit(w,null!);
            if(sustained){w.Full(w,null!);await Task.Delay(300);w.Full(w,null!);}
            w.Mute.IsChecked=true;w.Volume.Value=30;
            if(!w.primary.IsMuted || !w.secondary.IsMuted) throw new Exception("Mute failed");
            foreach(var fraction in new[]{.5,.9,.1})
            {
                w.Seek.Value=w.Seek.Maximum*fraction;
                await Task.Delay(650);
                if(Math.Abs(w.primary.PlaybackSession.Position.TotalSeconds-w.Seek.Maximum*fraction)>.08 ||
                    Math.Abs(w.secondary.PlaybackSession.Position.TotalSeconds-w.Seek.Maximum*fraction)>.08)
                    throw new Exception("Seek drift");
                log($"paused target {w.Seek.Maximum*fraction:F3} positions {w.primary.PlaybackSession.Position.TotalSeconds:F3}/{w.secondary.PlaybackSession.Position.TotalSeconds:F3}");
            }
            w.Seek.Value=Math.Max(0,w.Seek.Maximum-.35);
            await Task.Delay(400);
            w.TogglePlayback(w,null!);
            await Task.Delay(850);
            if(!w.ended) throw new Exception("Did not reach end");
            log($"end={w.ended} clock={w.timeline!.Position.TotalSeconds:F3}");
        }
        finally {w.Close(); await PendingRelease.WaitAsync(TimeSpan.FromSeconds(5));}
    }
}

public sealed partial class MainWindow
{
    internal ContentDialog? TestSettings;
    internal Action<ContentDialog,ComboBox,TextBox>? TestDialog;
    partial void SelectTestSettings(ref string path) => path=Path.Combine(Path.GetDirectoryName(path)!,"smoke-settings.json");
    partial void ObserveSettings(ContentDialog dialog, ComboBox themes, TextBox folder)
    {
        TestSettings=null;
        dialog.Opened+=(_,_)=>{TestDialog?.Invoke(dialog,themes,folder);TestSettings=dialog;};
    }
}
