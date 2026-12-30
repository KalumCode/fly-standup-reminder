using System.Media;
using System.Runtime.InteropServices;

namespace FlyStandupReminder;

/// <summary>
/// 置顶站立弹窗：无边框、TopMost、有扩展屏时弹在第一个扩展屏工作区右下角，否则主屏。
/// v1.1 两步交互：弹出后仅展示文案，点「我知道了」后窗口缩小为右下角小窗、
/// 开始 15 分钟倒计时（15:00 递减），倒计时归零自动关闭；
/// 「重新开始计时」表示已坐下，跳过站立期直接重新计时。
/// 非按钮区域（文案、倒计时、空白处）按住左键可拖动窗口。
/// </summary>
public sealed class StandupForm : Form
{
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Label _countdown;
    private readonly Label _message;
    private readonly Button _ackButton;
    private readonly Button _restartButton;
    private readonly TableLayoutPanel _buttonsPanel;
    private TimeSpan _remaining;
    private bool _countdownStarted;
    private bool _restart;

    /// <summary>弹窗结束：(是否点「重新开始计时」；false = 倒计时归零自动关闭)。</summary>
    public event Action<bool>? StandupEnded;

    /// <summary>用户点「我知道了」确认（宿主借此事驱动引擎开始站立倒计时）。</summary>
    public event Action? Acknowledged;

    // 无边框窗口拖动：借系统标题栏拖动逻辑（WM_NCLBUTTONDOWN + HTCAPTION）
    private const int WmNcLButtonDown = 0xA1;
    private const int HtCaption = 0x2;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    public StandupForm(ReminderConfig cfg, TimeSpan standDuration)
    {
        _remaining = standDuration;

        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(360, 190);
        var wa = PopupWorkArea();
        Location = PopupScreenPlanner.BottomRightLocation(wa, Size, 24, 24);
        BackColor = Color.FromArgb(32, 32, 32);

        _message = new Label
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

        // 确认后才开始倒计时：先隐藏自身，弹窗保持提醒文案
        _ackButton = new Button
        {
            Text = "我知道了",
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
        };
        _ackButton.FlatAppearance.BorderSize = 0;
        _ackButton.BackColor = Color.FromArgb(60, 60, 60);
        _ackButton.ForeColor = Color.White;
        _ackButton.Click += (_, _) => StartCountdown();

        _restartButton = new Button
        {
            Text = "重新开始计时",
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
        };
        _restartButton.FlatAppearance.BorderSize = 0;
        _restartButton.BackColor = Color.FromArgb(60, 60, 60);
        _restartButton.ForeColor = Color.White;
        _restartButton.Click += (_, _) =>
        {
            _restart = true;
            _timer.Stop();
            Close();
        };

        _buttonsPanel = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 40, ColumnCount = 2 };
        _buttonsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _buttonsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _buttonsPanel.Controls.Add(_ackButton, 0, 0);
        _buttonsPanel.Controls.Add(_restartButton, 1, 0);

        Controls.Add(_countdown);
        Controls.Add(_message);
        Controls.Add(_buttonsPanel);

        // 非按钮区域按住左键拖动窗口：文案、倒计时标签、窗体空白处
        MouseDown += BeginWindowDrag;
        _message.MouseDown += BeginWindowDrag;
        _countdown.MouseDown += BeginWindowDrag;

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
        // 倒计时不自动启动：等点「我知道了」（StartCountdown）后再 Start
    }

    private void StartCountdown()
    {
        if (_countdownStarted) return;
        _countdownStarted = true;
        // 确认后压缩为右下角小倒计时窗：仅剩倒计时 + 「重新开始计时」
        _message.Visible = false;
        Size = new Size(200, 88);
        var wa = PopupWorkArea();
        Location = PopupScreenPlanner.BottomRightLocation(wa, Size, 16, 16);
        _countdown.Font = new Font("Consolas", 14F, FontStyle.Bold);
        _buttonsPanel.Height = 30;
        // 确认后单按钮布局：「重新开始计时」独占按钮行
        _buttonsPanel.SetColumnSpan(_restartButton, 2);
        _ackButton.Visible = false;
        Acknowledged?.Invoke(); // 通知宿主驱动引擎进入站立期
        _timer.Start();
    }

    /// <summary>非按钮区域按下左键时启动系统窗口拖动（按钮区域仍正常点击）。</summary>
    private void BeginWindowDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WmNcLButtonDown, HtCaption, IntPtr.Zero);
    }

    private static string Format(TimeSpan t) =>
        $"{(int)t.TotalMinutes:D2}:{t.Seconds:D2}";

    /// <summary>弹窗目标屏：有扩展屏时取第一个扩展屏，否则主屏（规则见 PopupScreenPlanner）。</summary>
    private static Rectangle PopupWorkArea() =>
        PopupScreenPlanner.TargetWorkArea(
            Screen.AllScreens.Select(s => new PopupScreenPlanner.ScreenInfo(s.Primary, s.WorkingArea)).ToArray());

    /// <summary>暂停站立倒计时（与引擎暂停联动，防止僵尸站立态）。</summary>
    public void PauseCountdown() => _timer.Stop();

    /// <summary>恢复站立倒计时（未确认前无倒计时可恢复）。</summary>
    public void ResumeCountdown()
    {
        if (_countdownStarted) _timer.Start();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        _timer.Dispose();
        StandupEnded?.Invoke(_restart);
    }
}
