using System.Windows.Interop;
namespace HexMate;

public partial class App : Application
{
    private Store? store;
    private Mutex? instance;
    public static bool IsCheck { get; private set; }
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            if (IsCheck) return;
            MessageBox.Show("此操作没有完成。请检查输入或重新打开程序。\n\n" + args.Exception.Message, "海克斯搭档");
            args.Handled = true;
        };
        try
        {
            IsCheck = e.Args.Contains("--check");
            if (!IsCheck)
            {
                instance = new Mutex(true, @"Local\HexMate.Local.v1", out bool first);
                if (!first)
                {
                    Win.RestoreExisting();
                    Shutdown(); return;
                }
            }
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
            var home = IsCheck ? Path.Combine(Path.GetTempPath(), "HexMate-check-" + Guid.NewGuid().ToString("N")) : Store.DefaultFolder;
            store = new Store(home);
            var catalog = Catalog.Load();
            var win = new Shell(catalog, store);
            MainWindow = win;
            if (IsCheck)
            {
                var folder = Path.GetFullPath(e.Args.SkipWhile(a => a != "--check").Skip(1).FirstOrDefault() ?? "artifacts");
                win.ShowActivated = false;
                win.ShowInTaskbar = false;
                win.Left = -20000; win.Top = -20000; win.WindowStartupLocation = WindowStartupLocation.Manual;
                win.Loaded += async (_, _) =>
                {
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    try { await win.Check(folder); Shutdown(0); }
                    catch (Exception ex) { Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, "error.txt"), ex.ToString()); Shutdown(1); }
                };
            }
            win.Show();
        }
        catch (Exception ex)
        {
            if (IsCheck) File.WriteAllText("check-startup-error.txt", ex.ToString());
            else MessageBox.Show("无法启动海克斯搭档。请确保文件已下载完整，并使用 Windows 11 64 位系统。\n\n" + ex.Message, "海克斯搭档");
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        store?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
