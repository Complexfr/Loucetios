using System;
using Loucetios.Core;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Loucetios.UI
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(22, 26, 31), Side = Color.FromArgb(16, 19, 23), Surface = Color.FromArgb(31, 37, 44), Hover = Color.FromArgb(40, 47, 56);
        public static readonly Color Line = Color.FromArgb(58, 67, 78), Ink = Color.FromArgb(232, 236, 240), Muted = Color.FromArgb(164, 174, 185), Accent = Color.FromArgb(245, 176, 65);
        public static readonly Font Title = new Font("Segoe UI Semibold", 18f);
        public static Font Body, Strong, Heading;

        static Theme() { UseFonts(); }

        /// <summary>Segoe UI ne contient ni les caractères chinois, ni le devanagari.</summary>
        public static void UseFonts()
        {
            string family = Lang.Code == "zh" ? "Microsoft YaHei UI" : Lang.Code == "hi" ? "Nirmala UI" : null;
            Body = new Font(family ?? "Segoe UI", 9.75f);
            Strong = family == null ? new Font("Segoe UI Semibold", 10.5f) : new Font(family, 10.5f, FontStyle.Bold);
            Heading = family == null ? new Font("Segoe UI Semibold", 12f) : new Font(family, 12f, FontStyle.Bold);
        }

        public static Image Logo()
        {
            using (var s = typeof(Theme).Assembly.GetManifestResourceStream("logo.png")) return s == null ? null : new Bitmap(s);
        }

        public static Icon AppIcon()
        {
            using (var s = typeof(Theme).Assembly.GetManifestResourceStream("fenetre.ico")) return s == null ? null : new Icon(s);
        }

        public static void Rounded(Graphics g, Rectangle r, int radius, Color fill, Color border, float width)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = radius * 2;
            using (var p = new GraphicsPath())
            {
                p.AddArc(r.X, r.Y, d, d, 180, 90);
                p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                using (var pen = new Pen(border, width)) g.DrawPath(pen, p);
            }
        }

        /// <summary>Texte de l'interface. En arabe, il part de la droite.</summary>
        public static void Text(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags extra = 0)
        {
            if (Lang.RightToLeft) extra |= TextFormatFlags.RightToLeft | ((extra & TextFormatFlags.HorizontalCenter) == 0 ? TextFormatFlags.Right : 0);
            Draw(g, s, f, r, c, extra);
        }

        /// <summary>Texte dont la place ne dépend pas de la langue, comme les axes d'un graphique.</summary>
        public static void Draw(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags extra = 0)
        {
            TextRenderer.DrawText(g, s, f, r, c, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | extra);
        }

        static readonly float Dpi = ScreenDpi();
        static float ScreenDpi() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX; }
        public static int Px(int value) { return (int)Math.Round(value * Dpi / 96); }
    }

    /// <summary>Bouton plat. Windows écrit le texte d'un bouton inactif en noir, illisible sur un fond sombre.</summary>
    sealed class FlatButton : Button
    {
        static readonly Color Off = Color.FromArgb(122, 132, 143);

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled) { base.OnPaint(e); return; }
            e.Graphics.Clear(Theme.Back);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            Theme.Text(e.Graphics, Text, Font, ClientRectangle, Off, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Carte d'information : intitulé, valeur, commentaire.</summary>
    sealed class InfoCard : Control
    {
        readonly string _caption;
        string _value = "...", _note = "";

        public InfoCard(string caption)
        {
            _caption = caption;
            Dock = DockStyle.Fill;
            Height = 92;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void Show(string value, string note)
        {
            _value = value; _note = note;
            AccessibleName = _caption + " : " + value + ". " + note;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Back);
            Theme.Rounded(e.Graphics, new Rectangle(0, 0, Width - 1, Height - 1), Theme.Px(8), Theme.Surface, Theme.Surface, 1);
            int x = Theme.Px(14), y = Theme.Px(10), w = Width - 2 * x, h = Theme.Px(24);
            Theme.Text(e.Graphics, _caption, Theme.Body, new Rectangle(x, y, w, h), Theme.Muted);
            Theme.Text(e.Graphics, Lang.Ltr(_value), Theme.Strong, new Rectangle(x, y + h, w, h), Theme.Ink);
            Theme.Text(e.Graphics, _note, Theme.Body, new Rectangle(x, y + 2 * h, w, h), Theme.Muted);
        }
    }

    /// <summary>Choix exclusif dessiné en carte ou en ligne de menu. Reste un bouton radio : clavier et lecteurs d'écran fonctionnent.</summary>
    sealed class Choice : RadioButton
    {
        readonly string _description;
        readonly bool _menu;
        bool _hover;

        public Choice(string text, string description = null, bool menu = false)
        {
            Text = text;
            _description = description;
            _menu = menu;
            AccessibleDescription = description;
            AutoSize = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(_menu ? Theme.Side : Theme.Back);
            bool ring = Focused && ShowFocusCues;
            Color fill = Checked && _menu ? Theme.Surface : _hover ? Theme.Hover : _menu ? Theme.Side : Theme.Surface;
            Color border = ring ? Theme.Ink : _menu ? fill : Checked ? Theme.Accent : Theme.Line;
            Theme.Rounded(g, new Rectangle(1, 1, Width - 3, Height - 3), Theme.Px(8), fill, border, Checked && !_menu || ring ? 2 : 1);

            int x = Theme.Px(14);
            Color ink = Checked ? Theme.Accent : Theme.Ink;
            if (_description == null)
            {
                Theme.Text(g, Text, Theme.Strong, new Rectangle(x, 0, Width - 2 * x, Height), ink, TextFormatFlags.VerticalCenter | (_menu ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
                return;
            }
            int top = Theme.Px(12), line = Theme.Px(26);
            Theme.Text(g, Text, Theme.Heading, new Rectangle(x, top, Width - 2 * x, line), ink);
            Theme.Text(g, _description, Theme.Body, new Rectangle(x, top + line, Width - 2 * x, Height - top - line - Theme.Px(6)), Theme.Muted, TextFormatFlags.WordBreak);
        }
    }
}
