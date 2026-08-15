using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PacManWinForms;

public sealed class Form1 : Form
{
    private enum ScreenMode { Menu, Difficulty, HighScores, Game, Victory, GameOver }

    private readonly Game _game = new();
    private readonly System.Windows.Forms.Timer _timer;
    private ScreenMode _screen = ScreenMode.Menu;

    private bool _fullscreen;
    private FormBorderStyle _savedBorder;
    private FormWindowState _savedState;
    private Rectangle _savedBounds;
    private Point _mouseDown;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(
        IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    private IntPtr _taskbarHandle;
    private bool _taskbarWasHidden;

    public Form1()
    {
        Text = "PAC-MAN ULTIMATE";
        BackColor = Color.Black;
        ForeColor = Color.White;
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(900, 650);
        KeyPreview = true;

        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        UpdateStyles();

        _timer = new System.Windows.Forms.Timer { Interval = 30 };
        _timer.Tick += (_, _) =>
        {
            _game.Update();

            if (_game.State == GameState.Victory)
            {
                _screen = ScreenMode.Victory;
                _timer.Stop();
            }
            else if (_game.State == GameState.GameOver)
            {
                _screen = ScreenMode.GameOver;
                _timer.Stop();
            }

            Invalidate();
        };

        MouseDown += (_, e) => _mouseDown = e.Location;
        MouseMove += OnMouseMove;
        MouseUp += OnMouseUp;

        Shown += (_, _) =>
        {
            Activate();
            Focus();
            Invalidate();
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(Color.FromArgb(2, 4, 12));

        switch (_screen)
        {
            case ScreenMode.Menu:
                DrawMenu(g);
                break;
            case ScreenMode.Difficulty:
                DrawDifficulty(g);
                break;
            case ScreenMode.HighScores:
                DrawHighScores(g);
                break;
            case ScreenMode.Game:
                DrawGame(g);
                if (_game.State == GameState.Paused)
                    DrawPause(g);
                break;
            case ScreenMode.Victory:
                DrawVictory(g);
                break;
            case ScreenMode.GameOver:
                DrawGameOver(g);
                break;
        }
    }

    private void DrawMenu(Graphics g)
    {
        CenterText(g, "PAC-MAN", 55, Color.Gold, 65);
        CenterText(g, "ULTIMATE EDITION", 19, Color.Cyan, 150);

        Button(g, new Rectangle(Center(420), 270, 420, 62), "НАЧАТЬ ИГРУ");
        Button(g, new Rectangle(Center(420), 345, 420, 62), "РЕКОРДЫ");
        Button(g, new Rectangle(Center(420), 420, 420, 62), "УПРАВЛЕНИЕ");
        Button(g, new Rectangle(Center(420), 495, 420, 62), "ВЫХОД");

        CenterText(g, "ENTER — выбор сложности   •   F11 — полный экран", 13, Color.Silver, Height - 55);
    }

    private void DrawDifficulty(Graphics g)
    {
        CenterText(g, "ВЫБОР СЛОЖНОСТИ", 42, Color.Gold, 65);
        CenterText(g, "1–4 или мышью", 16, Color.Cyan, 145);

        DifficultyButton(g, 230, "1  •  ЛЕГКО", "5 жизней • медленные призраки");
        DifficultyButton(g, 330, "2  •  НОРМАЛЬНО", "3 жизни • классический баланс");
        DifficultyButton(g, 430, "3  •  СЛОЖНО", "2 жизни • быстрые призраки");
        DifficultyButton(g, 530, "4  •  БЕЗУМИЕ", "1 жизнь • очень быстрые призраки");

        CenterText(g, "ESC — назад", 13, Color.Silver, Height - 45);
    }

    private void DrawHighScores(Graphics g)
    {
        CenterText(g, "ТАБЛИЦА РЕКОРДОВ", 42, Color.Gold, 55);
        CenterText(g, "ТОП-10 ЛУЧШИХ РЕЗУЛЬТАТОВ", 14, Color.Cyan, 112);

        int x = Center(620);
        int y = 165;
        int rowH = 42;

        using var rankFont = new Font("Segoe UI", 15, FontStyle.Bold);
        using var nameFont = new Font("Segoe UI", 15, FontStyle.Bold);
        using var scoreFont = new Font("Consolas", 15, FontStyle.Bold);
        using var brush = new SolidBrush(Color.White);
        using var gold = new SolidBrush(Color.Gold);
        using var sf = new StringFormat
        {
            LineAlignment = StringAlignment.Center
        };

        for (int i = 0; i < 10; i++)
        {
            Rectangle row = new(x, y + i * rowH, 620, rowH - 4);
            using var bg = new SolidBrush(i == 0 ? Color.FromArgb(45, 45, 20) : Color.FromArgb(12, 18, 42));
            using var pen = new Pen(i == 0 ? Color.Gold : Color.FromArgb(35, 70, 130), 1);
            g.FillRectangle(bg, row);
            g.DrawRectangle(pen, row);

            if (i < Game.HighScores.Count)
            {
                HighScoreItem item = Game.HighScores[i];
                g.DrawString($"{i + 1,2}.", rankFont, i < 3 ? gold : brush,
                    new Rectangle(row.X + 15, row.Y, 60, row.Height), sf);
                g.DrawString(item.Name, nameFont, brush,
                    new Rectangle(row.X + 85, row.Y, 300, row.Height), sf);
                g.DrawString(item.Score.ToString("N0"), scoreFont, i < 3 ? gold : brush,
                    new Rectangle(row.X + 390, row.Y, 205, row.Height), sf);
            }
            else
            {
                using var emptyBrush = new SolidBrush(Color.FromArgb(120, 130, 150));
                g.DrawString($"{i + 1,2}.  ---", nameFont, emptyBrush,
                    new Rectangle(row.X + 15, row.Y, 580, row.Height), sf);
            }
        }

        Button(g, new Rectangle(Center(420), Math.Min(Height - 80, y + 10 * rowH + 20), 420, 58), "НАЗАД В МЕНЮ");
        CenterText(g, "ESC / M — назад", 12, Color.Silver, Height - 28);
    }

    private void DrawVictory(Graphics g)
    {
        using var overlay = new SolidBrush(Color.FromArgb(235, 0, 0, 0));
        g.FillRectangle(overlay, ClientRectangle);

        CenterText(g, "ПОБЕДА!", 58, Color.Gold, Height / 2 - 190);
        CenterText(g, "ВСЯ ЕДА СОБРАНА!", 22, Color.Cyan, Height / 2 - 105);
        CenterText(g, $"УРОВЕНЬ {_game.Level} ПРОЙДЕН", 18, Color.White, Height / 2 - 65);
        CenterText(g, $"СЧЁТ: {_game.Score:N0}", 20, Color.Gold, Height / 2 - 25);
        CenterText(g, "РЕКОРД УЖЕ СОХРАНЁН", 14, Color.LightGreen, Height / 2 + 10);

        int bw = 430;
        int bx = Center(bw);
        Button(g, new Rectangle(bx, Height / 2 + 35, bw, 62), "СЛЕДУЮЩИЙ УРОВЕНЬ");
        Button(g, new Rectangle(bx, Height / 2 + 115, bw, 62), "ГЛАВНОЕ МЕНЮ");

        CenterText(g, "ENTER / SPACE — следующий уровень    •    M / ESC — меню",
            12, Color.Silver, Height - 45);
    }

    private void DrawGameOver(Graphics g)
    {
        CenterText(g, "GAME OVER", 55, Color.Red, 80);
        CenterText(g, $"СЧЁТ: {_game.Score:N0}", 24, Color.Gold, 170);

        Button(g, new Rectangle(Center(420), 320, 420, 68), "ЗАНОВО");
        Button(g, new Rectangle(Center(420), 410, 420, 68), "ГЛАВНОЕ МЕНЮ");
        Button(g, new Rectangle(Center(420), 500, 420, 68), "ВЫХОД");
    }

    private void DrawGame(Graphics g)
    {
        int top = 65;
        int bottom = 40;
        int cell = Math.Max(12, Math.Min(
            Math.Max(1, ClientSize.Width / _game.Width),
            Math.Max(1, (ClientSize.Height - top - bottom) / _game.Height)));

        int mazeW = cell * _game.Width;
        int mazeH = cell * _game.Height;
        int ox = (ClientSize.Width - mazeW) / 2;
        int oy = top + Math.Max(0, (ClientSize.Height - top - bottom - mazeH) / 2);

        using var hudFont = new Font("Segoe UI", 13, FontStyle.Bold);
        using var hudBrush = new SolidBrush(Color.White);
        g.DrawString(
            $"SCORE {_game.Score:N0}    •    ❤️ {_game.Lives}    •    LEVEL {_game.Level}    •    {_game.DifficultyName}",
            hudFont, hudBrush, 18, 18);

        using var wall = new SolidBrush(Color.FromArgb(4, 12, 78));
        using var edge = new Pen(Color.FromArgb(30, 90, 255), Math.Max(2, cell / 11f));
        using var food = new SolidBrush(Color.Gold);
        using var power = new SolidBrush(Color.Magenta);

        for (int y = 0; y < _game.Height; y++)
        for (int x = 0; x < _game.Width; x++)
        {
            Rectangle r = new(ox + x * cell, oy + y * cell, cell, cell);
            int v = _game.GetCell(x, y);

            if (v == 1)
            {
                g.FillRectangle(wall, r);
                g.DrawRectangle(edge, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            }
            else if (v == 2)
            {
                // Еда находится строго в центре клетки и хорошо видна.
                int s = Math.Max(5, (int)(cell * 0.24f));
                g.FillEllipse(food, r.X + (cell - s) / 2, r.Y + (cell - s) / 2, s, s);
            }
            else if (v == 3)
            {
                int s = Math.Max(10, (int)(cell * 0.42f));
                g.FillEllipse(power, r.X + (cell - s) / 2, r.Y + (cell - s) / 2, s, s);
            }
        }

        foreach (Ghost ghost in _game.Ghosts)
            DrawGhost(g, ghost, ox, oy, cell);

        DrawPacman(g, ox, oy, cell);

        if (_game.Bonus.Active)
        {
            Rectangle r = new(
                ox + _game.Bonus.Cell.X * cell + (int)(cell * 0.20f),
                oy + _game.Bonus.Cell.Y * cell + (int)(cell * 0.20f),
                (int)(cell * 0.60f), (int)(cell * 0.60f));
            using var b = new SolidBrush(Color.MediumVioletRed);
            using var p = new Pen(Color.White, Math.Max(1, cell / 12f));
            g.FillEllipse(b, r);
            g.DrawEllipse(p, r);
        }

        string status = _game.GhostsScared
            ? "⚡ ПРИЗРАКИ НАПУГАНЫ — ЛОВИ ИХ!"
            : "СТРЕЛКИ / WASD • P — ПАУЗА • F11 — FULLSCREEN";

        CenterText(g, status, 10, _game.GhostsScared ? Color.Magenta : Color.Cyan, Height - 30);
    }

    private static PointF CellCenter(int ox, int oy, int cell, float x, float y) =>
        new(ox + x * cell + cell / 2f, oy + y * cell + cell / 2f);

    private void DrawPacman(Graphics g, int ox, int oy, int cell)
    {
        Pacman p = _game.Pacman;
        int size = Math.Max(10, (int)(cell * 0.58f));
        PointF center = CellCenter(ox, oy, cell, p.X, p.Y);
        Rectangle r = new(
            (int)Math.Round(center.X - size / 2f),
            (int)Math.Round(center.Y - size / 2f),
            size, size);

        float start = p.Direction switch
        {
            Direction.Right => 35,
            Direction.Up => 125,
            Direction.Left => 215,
            Direction.Down => 305,
            _ => 35
        };

        using var yellow = new SolidBrush(Color.Gold);
        using var black = new SolidBrush(Color.Black);

        g.FillPie(yellow, r, start, 290);

        int eye = Math.Max(3, size / 8);
        g.FillEllipse(black, r.X + size * 2 / 3, r.Y + size / 4, eye, eye);
    }

    private void DrawGhost(Graphics g, Ghost ghost, int ox, int oy, int cell)
    {
        int s = Math.Max(10, (int)(cell * 0.58f));
        PointF center = CellCenter(ox, oy, cell, ghost.X, ghost.Y);
        int x = (int)Math.Round(center.X - s / 2f);
        int y = (int)Math.Round(center.Y - s / 2f);
        Color c = _game.GhostsScared ? Color.FromArgb(50, 90, 255) : ghost.Color;

        using var body = new SolidBrush(c);
        using var white = new SolidBrush(Color.White);
        using var black = new SolidBrush(Color.Black);

        g.FillEllipse(body, x, y, s, s);
        g.FillRectangle(body, x, y + s / 2, s, s / 2);

        int ew = Math.Max(4, s / 4);
        int ey = y + s / 4;

        g.FillEllipse(white, x + s / 4 - ew / 2, ey, ew, ew);
        g.FillEllipse(white, x + s * 3 / 4 - ew / 2, ey, ew, ew);

        int bs = Math.Max(2, ew / 2);
        g.FillEllipse(black, x + s / 4 - bs / 2, ey + ew / 4, bs, bs);
        g.FillEllipse(black, x + s * 3 / 4 - bs / 2, ey + ew / 4, bs, bs);
    }

    private void DrawPause(Graphics g)
    {
        using var overlay = new SolidBrush(Color.FromArgb(205, 0, 0, 0));
        g.FillRectangle(overlay, ClientRectangle);

        CenterText(g, "ПАУЗА", 52, Color.White, Height / 2 - 150);
        CenterText(g, "Игра остановлена", 15, Color.Silver, Height / 2 - 80);

        int bw = 430;
        int bx = Center(bw);
        Button(g, new Rectangle(bx, Height / 2 - 30, bw, 62), "ПРОДОЛЖИТЬ");
        Button(g, new Rectangle(bx, Height / 2 + 50, bw, 62), "ГЛАВНОЕ МЕНЮ");
        Button(g, new Rectangle(bx, Height / 2 + 130, bw, 62), "ВЫЙТИ ИЗ ИГРЫ");

        CenterText(g, "ENTER / P — продолжить    •    M / ESC — меню", 12,
            Color.Cyan, Height - 55);
    }

    private void DifficultyButton(Graphics g, int y, string title, string description)
    {
        Rectangle r = new(Center(500), y, 500, 68);
        Button(g, r, title);
        CenterText(g, description, 11, Color.Silver, y + 73);
    }

    private void Button(Graphics g, Rectangle r, string text)
    {
        using var fill = new SolidBrush(Color.FromArgb(18, 25, 62));
        using var pen = new Pen(Color.Cyan, 2);
        using var font = new Font("Segoe UI", 15, FontStyle.Bold);
        using var brush = new SolidBrush(Color.White);
        using var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };

        g.FillRectangle(fill, r);
        g.DrawRectangle(pen, r);
        g.DrawString(text, font, brush, r, sf);
    }

    private void CenterText(Graphics g, string text, float size, Color color, float y)
    {
        using var font = new Font("Segoe UI", size, FontStyle.Bold);
        using var brush = new SolidBrush(color);
        SizeF s = g.MeasureString(text, font);
        g.DrawString(text, font, brush, (Width - s.Width) / 2f, y);
    }

    private int Center(int width) => (ClientSize.Width - width) / 2;

    private void OnMouseMove(object? sender, MouseEventArgs e)
    {
        if (_screen != ScreenMode.Game || e.Button != MouseButtons.Left ||
            _game.State != GameState.Playing)
            return;

        int dx = e.X - _mouseDown.X;
        int dy = e.Y - _mouseDown.Y;

        if (Math.Abs(dx) < 20 && Math.Abs(dy) < 20)
            return;

        _game.SetPacmanDirection(
            Math.Abs(dx) > Math.Abs(dy)
                ? (dx > 0 ? Direction.Right : Direction.Left)
                : (dy > 0 ? Direction.Down : Direction.Up));

        _mouseDown = e.Location;
    }

    private void OnMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        Point p = e.Location;

        if (_screen == ScreenMode.Menu)
        {
            if (MenuHit(p, 270))
            {
                _screen = ScreenMode.Difficulty;
                Invalidate();
            }
            else if (MenuHit(p, 345))
            {
                _screen = ScreenMode.HighScores;
                Invalidate();
            }
            else if (MenuHit(p, 420))
            {
                MessageBox.Show(
                    "Стрелки / WASD — движение\nP — пауза\nF11 — полный экран\nEsc — назад\nМышь — свайп\n\nКрасный призрак преследует Пакмана.\nРозовый и голубой используют разные маршруты.",
                    "Управление",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            else if (MenuHit(p, 495))
                Close();

            return;
        }

        if (_screen == ScreenMode.HighScores)
        {
            int by = Math.Min(Height - 80, 165 + 10 * 42 + 20);
            if (new Rectangle(Center(420), by, 420, 58).Contains(p))
                ShowMenu();
            return;
        }

        if (_screen == ScreenMode.Difficulty)
        {
            if (DifficultyHit(p, 230)) EnterGame(Difficulty.Easy);
            else if (DifficultyHit(p, 330)) EnterGame(Difficulty.Normal);
            else if (DifficultyHit(p, 430)) EnterGame(Difficulty.Hard);
            else if (DifficultyHit(p, 530)) EnterGame(Difficulty.Nightmare);
            else if (p.Y > Height - 80) ShowMenu();

            return;
        }

        if (_screen == ScreenMode.Victory)
        {
            int bx = Center(430);
            if (new Rectangle(bx, Height / 2 + 35, 430, 62).Contains(p))
            {
                _game.StartNextLevel();
                _screen = ScreenMode.Game;
                _timer.Start();
                Focus();
                Invalidate();
            }
            else if (new Rectangle(bx, Height / 2 + 115, 430, 62).Contains(p))
            {
                ShowMenu();
            }
            return;
        }

        if (_screen == ScreenMode.GameOver)
        {
            if (Hit(p, 320, 68))
            {
                _screen = ScreenMode.Difficulty;
                Invalidate();
            }
            else if (Hit(p, 410, 68))
                ShowMenu();
            else if (Hit(p, 500, 68))
                Close();

            return;
        }

        if (_screen == ScreenMode.Game && _game.State == GameState.Paused)
        {
            int cx = Center(430);
            if (new Rectangle(cx, Height / 2 - 30, 430, 62).Contains(p))
            {
                _game.PauseGame();
                Invalidate();
            }
            else if (new Rectangle(cx, Height / 2 + 50, 430, 62).Contains(p))
            {
                // Возврат в меню НЕ отключает F11.
                ShowMenu();
            }
            else if (new Rectangle(cx, Height / 2 + 130, 430, 62).Contains(p))
            {
                Close();
            }
        }
    }

    private bool Hit(Point p, int y, int h) =>
        new Rectangle(Center(420), y, 420, h).Contains(p);

    private bool MenuHit(Point p, int y) =>
        new Rectangle(Center(420), y, 420, 62).Contains(p);

    private bool DifficultyHit(Point p, int y) =>
        new Rectangle(Center(500), y, 500, 68).Contains(p);

    private void EnterGame(Difficulty difficulty)
    {
        _game.SetDifficulty(difficulty);
        _game.StartGame(1);
        _screen = ScreenMode.Game;
        _timer.Start();
        Focus();
        Invalidate();
    }

    private void ShowMenu()
    {
        _timer.Stop();
        _screen = ScreenMode.Menu;
        Invalidate();
        Focus();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F11)
        {
            SetFullscreen(!_fullscreen);
            return true;
        }

        if (keyData == Keys.Escape)
        {
            if (_screen == ScreenMode.Game && _game.State == GameState.Paused)
            {
                ShowMenu();
                return true;
            }

            if (_screen == ScreenMode.Difficulty || _screen == ScreenMode.HighScores)
            {
                ShowMenu();
                return true;
            }

            if (_fullscreen)
            {
                SetFullscreen(false);
                return true;
            }
        }

        if (_screen == ScreenMode.Game &&
            _game.State == GameState.Paused &&
            (keyData == Keys.M || keyData == Keys.Home))
        {
            ShowMenu();
            return true;
        }

        if (_screen == ScreenMode.Game && _game.State == GameState.Paused &&
            (keyData == Keys.Enter || keyData == Keys.P))
        {
            _game.PauseGame();
            Invalidate();
            return true;
        }

        if (_screen == ScreenMode.Menu && keyData == Keys.Enter)
        {
            _screen = ScreenMode.Difficulty;
            Invalidate();
            return true;
        }

        if (_screen == ScreenMode.HighScores &&
            (keyData == Keys.M || keyData == Keys.Home || keyData == Keys.Enter))
        {
            ShowMenu();
            return true;
        }

        if (_screen == ScreenMode.Difficulty)
        {
            if (keyData == Keys.D1 || keyData == Keys.NumPad1) { EnterGame(Difficulty.Easy); return true; }
            if (keyData == Keys.D2 || keyData == Keys.NumPad2) { EnterGame(Difficulty.Normal); return true; }
            if (keyData == Keys.D3 || keyData == Keys.NumPad3) { EnterGame(Difficulty.Hard); return true; }
            if (keyData == Keys.D4 || keyData == Keys.NumPad4) { EnterGame(Difficulty.Nightmare); return true; }
        }

        if (_screen == ScreenMode.Game)
        {
            if (keyData == Keys.P)
            {
                _game.PauseGame();
                Invalidate();
                return true;
            }

            Direction? d = keyData switch
            {
                Keys.Up or Keys.W => Direction.Up,
                Keys.Down or Keys.S => Direction.Down,
                Keys.Left or Keys.A => Direction.Left,
                Keys.Right or Keys.D => Direction.Right,
                _ => null
            };

            if (d.HasValue)
            {
                _game.SetPacmanDirection(d.Value);
                return true;
            }
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void SetFullscreen(bool value)
    {
        if (value == _fullscreen)
            return;

        if (value)
        {
            _savedBorder = FormBorderStyle;
            _savedState = WindowState;
            _savedBounds = Bounds;

            Screen screen = Screen.FromControl(this);
            Rectangle bounds = screen.Bounds;

            _taskbarHandle = FindWindow("Shell_TrayWnd", null);
            if (_taskbarHandle != IntPtr.Zero)
            {
                ShowWindow(_taskbarHandle, SW_HIDE);
                _taskbarWasHidden = true;
            }

            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Normal;
            TopMost = true;
            Bounds = bounds;

            SetWindowPos(Handle, HWND_TOPMOST,
                bounds.X, bounds.Y, bounds.Width, bounds.Height,
                SWP_NOACTIVATE | SWP_SHOWWINDOW);

            _fullscreen = true;
        }
        else
        {
            if (_taskbarWasHidden && _taskbarHandle != IntPtr.Zero)
                ShowWindow(_taskbarHandle, SW_SHOW);

            _taskbarWasHidden = false;
            _taskbarHandle = IntPtr.Zero;

            TopMost = false;
            FormBorderStyle = _savedBorder;
            WindowState = _savedState;
            Bounds = _savedBounds;
            _fullscreen = false;
        }

        Activate();
        Focus();
        Invalidate();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _timer.Stop();
        _timer.Dispose();

        if (_taskbarWasHidden && _taskbarHandle != IntPtr.Zero)
            ShowWindow(_taskbarHandle, SW_SHOW);

        base.OnFormClosed(e);
    }
}
