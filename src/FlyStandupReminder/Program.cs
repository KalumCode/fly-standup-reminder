namespace FlyStandupReminder;

internal static class Program
{
    private const string MutexName = @"Local\FlyStandupReminder.SingleInstance";

    public static string BaseDir => AppDomain.CurrentDomain.BaseDirectory;
    public static string ConfigPath => Path.Combine(BaseDir, "config.json");

    [STAThread]
    public static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("程序已在运行。", "桌面站立提醒",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new AppContext());
    }

    /// <summary>
    /// 应用宿主：接线 引擎 ↔ 弹窗 ↔ 日志（Task 7 将迁移进 TrayController 并叠加托盘 UI）。
    /// </summary>
    private sealed class AppContext : ApplicationContext
    {
        private readonly RunLogger _logger = new(BaseDir);
        private readonly ReminderEngineCore _engine;
        private StandupForm? _form;

        public AppContext()
        {
            _engine = new ReminderEngineCore(
                clock: () => DateTime.Now,
                configProvider: () => ConfigStore.Load(ConfigPath),
                configFellBackProbe: () => ConfigStore.LastLoadFellBack);
            _engine.RemindDue += OnRemindDue;
            _engine.StandupClosed += OnStandupClosed;
            _engine.ConfigFellBack += cfg =>
                _logger.Log($"配置异常已回退默认值（{cfg.IntervalMinutes}分钟/站立{cfg.StandMinutes}分钟）");

            _engine.Start();
            _logger.Log($"程序启动，首次提醒 {_engine.NextReminderAt:HH:mm}");

            var tick = new System.Windows.Forms.Timer { Interval = 1000 };
            tick.Tick += (_, _) => _engine.Tick();
            tick.Start();

            _logger.Cleanup();
        }

        private void OnRemindDue()
        {
            var cfg = ConfigStore.Current;
            var form = new StandupForm(cfg, TimeSpan.FromMinutes(cfg.StandMinutes));
            form.StandupEnded += manual =>
            {
                _form = null;
                if (manual)
                {
                    _engine.CloseStandupManually();
                }
            };
            _form = form;
            form.Show();
            _logger.Log($"提醒弹出，站立 {cfg.StandMinutes} 分钟");
        }

        private void OnStandupClosed(TimeSpan duration, bool auto)
        {
            _logger.Log(
                $"站立结束({(auto ? "自动" : "手动")} {duration:mm\\:ss})，下轮提醒 {_engine.NextReminderAt:HH:mm}");
            if (_form is { IsDisposed: false })
            {
                _form.Close();
            }
            _form = null;
        }
    }
}
