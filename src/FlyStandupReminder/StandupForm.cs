using System.Media;

namespace FlyStandupReminder;

/// <summary>
/// 置顶站立弹窗：无边框、TopMost、主屏工作区右下角；
/// 倒计时归零自动关闭，点「知道了」手动关闭。
/// </summary>
public sealed class StandupForm : Form
{
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Label _countdown;
    private TimeSpan _remaining;
    private bool _manualClose;

    /// <summary>弹窗结束：(是否手动关闭)。</summary>
    public event Action<bool>? StandupEnded;

    public StandupForm(ReminderConfig cfg, TimeSpan standDuration)
    {
        _remaining = standDuration;

        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(360, 150);
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 24, wa.Bottom - Height - 24);
        BackColor = Color.FromArgb(32, 32, 32);

        var message = new Label
        {
            Text = cfg.Message,
            ForeColor = Color.White,
            Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Top,
            Height = 60,
        };
        _countdown = new Label
        {
            Text = Format(standDuration),
            ForeColor = Color.FromArgb(255, 199, 63),
            Font = new Font("Consolas", 20F, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Fill,
        };
        var ok = new Button
        {
            Text = "知道了",
            Dock = DockStyle.Bottom,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
        };
        ok.FlatAppearance.BorderSize = 0;
        ok.BackColor = Color.FromArgb(60, 60, 60);
        ok.ForeColor = Color.White;
        ok.Click += (_, _) => { _manualClose = true; Close(); };

        Controls.Add(_countdown);
        Controls.Add(message);
        Controls.Add(ok);

        if (cfg.SoundEnabled)
        {
            SystemSounds.Exclamation.Play();
        }

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (_, _) =>
        {
            _remaining -= TimeSpan.FromSeconds(1);
            _countdown.Text = Format(_remaining);
            if (_remaining <= TimeSpan.Zero)
            {
                _timer.Stop();
                Close();
            }
        };
        _timer.Start();
    }

    private static string Format(TimeSpan t) =>
        $"{(int)t.TotalMinutes:D2}:{t.Seconds:D2}";

    /// <summary>暂停站立倒计时（与引擎暂停联动，防止僵尸站立态）。</summary>
    public void PauseCountdown() => _timer.Stop();

    /// <summary>恢复站立倒计时。</summary>
    public void ResumeCountdown() => _timer.Start();

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        _timer.Dispose();
        StandupEnded?.Invoke(_manualClose);
    }
}
