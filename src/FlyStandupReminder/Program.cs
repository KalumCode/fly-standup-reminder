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
        Application.Run(new TrayController());
    }
}
