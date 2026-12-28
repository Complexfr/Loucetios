using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Loucetios.Core;
using Loucetios.Windows;

namespace Loucetios.UI
{
    public sealed partial class MainForm : Form
    {
        const int Home = 0, Settings = 1, Measures = 2, FlightPage = 3, Presets = 4, Scripts = 5, Pc = 6, CarePage = 7;

        static readonly Color Back = Theme.Back, Surface = Theme.Surface, Line = Theme.Line, Ink = Theme.Ink, Muted = Theme.Muted, Accent = Theme.Accent;
        static readonly Font Body = Theme.Body;

        readonly Func<ScanResult> _scan;
        readonly InfoCard _cpu = new InfoCard("Processeur"), _gpu = new InfoCard("Carte graphique"), _ram = new InfoCard("Mémoire vive"), _screen = new InfoCard("Écran");
        readonly Label _headline = Caption("", Theme.Heading, Ink), _summary = Caption("", Body, Muted), _status = Caption("", Body, Muted), _pcHint = Caption("", Body, Muted), _dcsCaption = Caption("Dossier DCS", Body, Muted);
        readonly ComboBox _dcs = new ComboBox();
        readonly Choice[] _profiles, _usages, _views;
        readonly Control[] _pages = new Control[8];
        readonly DataGridView _settings = Grid(), _findings = Grid(), _presets = Grid();
        readonly Button _apply, _undo, _cache, _report, _rescan, _all, _none, _seeSettings, _seePc;
        readonly Button _saveCurrent, _saveProposal, _load, _rename, _delete, _import, _export;
        readonly PresetStore _store = new PresetStore(ScanResult.PresetRoot);

        ScanResult _result;
        Analysis _analysis;
        bool _loading;

        public MainForm(Func<ScanResult> scan)
        {
            _scan = scan;
            Text = "Loucetios " + Application.ProductVersion;
            Icon = Theme.AppIcon();
            Font = Body;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Back;
            ForeColor = Ink;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1140, 760);
            MinimumSize = new Size(1000, 700);

            _profiles = new[]
            {
                new Choice("Performances", "Le plus d'images par seconde. Les effets coûteux sont réduits."),
                new Choice("Équilibré", "Un jeu fluide qui garde une belle image."),
                new Choice("Qualité", "La plus belle image que votre PC peut suivre.")
            };
            _usages = new[] { new Choice("Sur écran"), new Choice("En VR") };
            _views = new[] { new Choice("Accueil", null, true), new Choice("Réglages DCS", null, true), new Choice("Mesures", null, true), new Choice("Mode vol", null, true), new Choice("Mes presets", null, true), new Choice("Scripts et mods", null, true), new Choice("PC et Windows", null, true), new Choice("Entretien", null, true) };
            _profiles[0].Checked = _usages[0].Checked = _views[Home].Checked = true;

            _apply = Action("Optimiser DCS", true, Apply);
            _undo = Action("Annuler la dernière application", false, Undo);
            _cache = Action("Vider le cache de shaders", false, ClearCache);
            _report = Action("Exporter le rapport", false, Export);
            _rescan = Action("Relancer l'analyse", false, StartScan);
            _all = Action("Tout cocher", false, () => CheckAll(true));
            _none = Action("Tout décocher", false, () => CheckAll(false));
            _seeSettings = Action("Voir le détail", false, () => _views[Settings].Checked = true);
            _seePc = Action("Voir les conseils pour le PC", false, () => _views[Pc].Checked = true);
            _saveCurrent = Action("Enregistrer mes réglages actuels", false, () => SavePreset(false));
            _saveProposal = Action("Enregistrer la proposition cochée", false, () => SavePreset(true));
            _load = Action("Appliquer ce preset", true, LoadPreset);
            _rename = Action("Renommer", false, RenamePreset);
            _delete = Action("Supprimer", false, DeletePreset);
            _import = Action("Importer", false, ImportPreset);
            _export = Action("Partager", false, ExportPreset);

            CreatePages();
            Build();
            foreach (var r in _profiles.Concat(_usages)) r.CheckedChanged += (s, e) => { if (((RadioButton)s).Checked && !_loading) Analyse(); };
            foreach (var r in _views) r.CheckedChanged += (s, e) => { if (((RadioButton)s).Checked) ShowView(); };
            _dcs.SelectedIndexChanged += (s, e) => { if (!_loading) { DetectUsage(); Analyse(); } };
            _seeSettings.Enabled = _seePc.Enabled = true;
            ShowView();
            Shown += (s, e) => StartScan();
        }

        // ---------------------------------------------------------------- Construction

        static Label Caption(string text, Font font, Color color)
        {
            return new Label { Text = text, Font = font, ForeColor = color, AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
        }

        static Button Action(string text, bool primary, Action run)
        {
            var b = new Button
            {
                Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, Padding = new Padding(10, 5, 10, 5), Margin = new Padding(0, 0, 8, 0),
                BackColor = primary ? Accent : Surface, ForeColor = primary ? Back : Ink, Enabled = false
            };
            b.FlatAppearance.BorderColor = primary ? Accent : Line;
            b.Click += (s, e) => run();
            return b;
        }

        static DataGridView Grid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, BackgroundColor = Surface, GridColor = Line, BorderStyle = BorderStyle.None, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false, EnableHeadersVisualStyles = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, Margin = new Padding(0)
            };
            g.RowTemplate.MinimumHeight = Theme.Px(40);
            var pad = new Padding(6, 6, 6, 6);
            g.DefaultCellStyle = new DataGridViewCellStyle { Font = Body, BackColor = Surface, ForeColor = Ink, SelectionBackColor = Color.FromArgb(44, 53, 63), SelectionForeColor = Ink, WrapMode = DataGridViewTriState.True, Padding = pad, Alignment = DataGridViewContentAlignment.MiddleLeft };
            g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { Font = Body, BackColor = Back, ForeColor = Muted, SelectionBackColor = Back, SelectionForeColor = Muted, Padding = pad, Alignment = DataGridViewContentAlignment.MiddleLeft };
            return g;
        }

        static DataGridViewTextBoxColumn Column(string title, float weight)
        {
            return new DataGridViewTextBoxColumn { HeaderText = title, ReadOnly = true, FillWeight = weight, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable };
        }

        static FlowLayoutPanel Row(params Control[] controls)
        {
            var p = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
            p.Controls.AddRange(controls);
            return p;
        }

        static TableLayoutPanel Stack(params Control[] rows)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var c in rows)
            {
                t.RowStyles.Add(c is DataGridView ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
                t.Controls.Add(c);
            }
            return t;
        }

        /// <summary>Colonnes de même largeur. Des boutons radio placés ensemble s'excluent entre eux.</summary>
        static TableLayoutPanel Columns(int height, params Control[] cells)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, Height = height, ColumnCount = cells.Length, RowCount = 1, Margin = new Padding(0, 0, 0, 18) };
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int i = 0; i < cells.Length; i++)
            {
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cells.Length));
                cells[i].Dock = DockStyle.Fill;
                cells[i].Margin = new Padding(0, 0, i == cells.Length - 1 ? 0 : 12, 0);
                t.Controls.Add(cells[i]);
            }
            return t;
        }

        void Build()
        {
            BuildGrids();
            _dcs.DropDownStyle = ComboBoxStyle.DropDownList;
            _dcs.FlatStyle = FlatStyle.Flat;
            _dcs.BackColor = Surface;
            _dcs.ForeColor = Ink;
            _dcs.Width = 180;
            _dcs.Margin = new Padding(0, 8, 0, 0);
            _dcsCaption.Margin = new Padding(28, 11, 8, 0);

            // Accueil
            var usage = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
            foreach (var u in _usages) { u.Size = new Size(130, 40); u.Margin = new Padding(0, 0, 10, 0); usage.Controls.Add(u); }
            var play = Row(usage, TargetBox(), _dcsCaption, _dcs);
            play.Margin = new Padding(0, 0, 0, 22);
            _summary.MaximumSize = new Size(860, 0);
            _pages[Home] = Stack(
                Caption("Votre PC", Theme.Heading, Ink), Columns(92, _cpu, _gpu, _ram, _screen),
                Caption("Que voulez-vous privilégier ?", Theme.Heading, Ink), Columns(98, _profiles),
                Caption("Comment jouez-vous ?", Theme.Heading, Ink), play,
                _headline, _summary, Row(_seeSettings, _seePc));

            // Autres pages
            _pages[Settings] = Stack(Caption("Décochez ce que vous voulez garder tel quel. Le profil se choisit sur l'accueil.", Body, Muted), Row(_all, _none), _settings);
            _pages[Pc] = Stack(_pcHint, _findings, Below(_windows, _undoWindows, _report));
            BuildPages();
            _pages[Presets] = Stack(Caption("Un preset garde toutes vos options graphiques sous un nom. Créez-en autant que vous voulez.", Body, Muted), Row(_saveCurrent, _saveProposal, _situations), _presets, Below(_load, _rename, _delete, _export, _copyCode), Below(_import, _pasteCode));

            var pages = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
            foreach (var p in _pages) pages.Controls.Add(p);
            _status.MaximumSize = new Size(860, 0);
            _status.Margin = new Padding(0, 10, 0, 0);
            var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(28, 22, 28, 16), Margin = new Padding(0) };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var actions = Row(_apply, _undo);
            actions.Margin = new Padding(0);
            main.Controls.Add(pages);
            main.Controls.Add(actions);
            main.Controls.Add(_status);

            // Menu
            var logo = new PictureBox { Image = Theme.Logo(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(52, 52), Margin = new Padding(0, 0, 10, 0) };
            var name = Caption("Loucetios", Theme.Title, Ink);
            name.Margin = new Padding(0);
            var version = Caption("Version " + Application.ProductVersion, Body, Muted);
            version.Margin = new Padding(3, 0, 0, 0);
            var title = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(0) };
            title.Controls.Add(name);
            title.Controls.Add(version);
            var brand = Row(logo, title);
            brand.WrapContents = false;
            brand.Margin = new Padding(0, 0, 0, 22);
            var side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Theme.Side, Padding = new Padding(14, 20, 14, 16), Margin = new Padding(0) };
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            side.Controls.Add(brand);
            foreach (var v in _views)
            {
                v.Height = 42;
                v.Dock = DockStyle.Fill;
                v.Margin = new Padding(0, 0, 0, 4);
                side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                side.Controls.Add(v);
            }
            side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            side.Controls.Add(new Panel { Margin = new Padding(0), Size = new Size(1, 1) });
            side.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _rescan.Margin = new Padding(0);
            side.Controls.Add(_rescan);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 236));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(side);
            root.Controls.Add(main);
            Controls.Add(root);
        }

        static FlowLayoutPanel Below(params Control[] controls)
        {
            var p = Row(controls);
            p.Margin = new Padding(0, 12, 0, 0);
            return p;
        }

        void BuildGrids()
        {
            _settings.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", Width = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.None });
            _settings.Columns.AddRange(Column("Réglage", 24), Column("Actuel", 13), Column("Proposé", 13), Column("Impact", 9), Column("Pourquoi", 50));
            _settings.Columns[3].DefaultCellStyle.ForeColor = _settings.Columns[3].DefaultCellStyle.SelectionForeColor = Accent;
            _settings.Columns[5].DefaultCellStyle.ForeColor = _settings.Columns[5].DefaultCellStyle.SelectionForeColor = Muted;
            _settings.CurrentCellDirtyStateChanged += (s, e) => { if (_settings.IsCurrentCellDirty) _settings.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            _settings.CellValueChanged += (s, e) =>
            {
                if (_loading || e.RowIndex < 0 || e.ColumnIndex != 0) return;
                ((Recommendation)_settings.Rows[e.RowIndex].Tag).Selected = (bool)_settings.Rows[e.RowIndex].Cells[0].Value;
                RefreshButtons();
            };

            _findings.Columns.AddRange(Column("Priorité", 11), Column("Constat", 32), Column("Que faire", 50));
            _findings.Columns.Add(Column("", 18));
            _findings.Columns[3].DefaultCellStyle.ForeColor = _findings.Columns[3].DefaultCellStyle.SelectionForeColor = Accent;
            _findings.Columns[3].DefaultCellStyle.Font = new Font(Body, FontStyle.Underline);
            _findings.CellClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == 3) Open(((Finding)_findings.Rows[e.RowIndex].Tag).ActionUri); };
            _findings.CellMouseMove += (s, e) => _findings.Cursor = e.RowIndex >= 0 && e.ColumnIndex == 3 && ((Finding)_findings.Rows[e.RowIndex].Tag).ActionUri != null ? Cursors.Hand : Cursors.Default;

            _presets.Columns.AddRange(Column("Nom", 45), Column("Enregistré le", 25), Column("Par rapport à vos réglages actuels", 40));
            _presets.SelectionChanged += (s, e) => RefreshPresetButtons();
        }

        // ---------------------------------------------------------------- Analyse

        DcsInstall Dcs { get { return _dcs.SelectedItem as DcsInstall; } }
        Profile CurrentProfile { get { return (Profile)Array.FindIndex(_profiles, r => r.Checked); } }
        Usage CurrentUsage { get { return _usages[1].Checked ? Usage.VR : Usage.Screen; } }

        void StartScan()
        {
            _status.Text = "Lecture seule : rien n'est modifié pendant l'analyse.";
            foreach (var b in new[] { _apply, _undo, _cache, _report, _rescan }) b.Enabled = false;
            DisablePages();
            _headline.Text = "Analyse en cours...";
            var worker = new BackgroundWorker();
            worker.DoWork += (s, e) => e.Result = _scan();
            worker.RunWorkerCompleted += (s, e) =>
            {
                worker.Dispose();
                _rescan.Enabled = true;
                if (e.Error != null) { _headline.Text = "L'analyse a échoué"; _summary.Text = e.Error.Message; return; }
                _result = (ScanResult)e.Result;
                _loading = true;
                _dcs.Items.Clear();
                foreach (var d in _result.Dcs) _dcs.Items.Add(d);
                if (_dcs.Items.Count > 0) _dcs.SelectedIndex = 0;
                _loading = false;
                _dcs.Visible = _dcsCaption.Visible = _dcs.Items.Count > 1;
                DetectUsage();
                Analyse();
            };
            worker.RunWorkerAsync();
        }

        static string ShortName(string name)
        {
            name = Regex.Replace(name, @"\((TM|R)\)|NVIDIA |\d+-Core Processor|\bCPU\b.*|\d+th Gen |Intel |AMD ", "", RegexOptions.IgnoreCase);
            return Regex.Replace(name, @"\s+", " ").Trim();
        }

        void ShowHardware()
        {
            var pc = _result.Pc;
            const string none = "Non détecté";
            string[] cpu = { "Limité pour DCS", "Moyen pour DCS", "Rapide pour DCS", "Très rapide pour DCS" };
            string[] gpu = { "Très juste", "Juste", "Suffisante", "Confortable" };
            bool known = _analysis != null;
            _cpu.Show(pc.CpuName == "" ? none : ShortName(pc.CpuName), known ? cpu[_analysis.CpuLevel] : "");
            _gpu.Show(pc.GpuName == "" ? none : ShortName(pc.GpuName), known ? gpu[_analysis.GpuLevel] : "");
            _ram.Show(pc.RamGb <= 0 ? none : (Math.Round(pc.RamGb) + " Go " + pc.RamType).Trim(), pc.RamGb <= 0 ? "" : pc.RamGb < 31 ? "Juste : 32 Go conseillés" : pc.RamGb < 60 ? "Suffisante" : "Confortable");
            _screen.Show(pc.ScreenWidth <= 0 ? none : pc.ScreenWidth + " x " + pc.ScreenHeight, (pc.RefreshHz > 0 ? pc.RefreshHz + " Hz" : "") + (known ? ", objectif " + _analysis.TargetFps + " images/s" : ""));
        }

        void DetectUsage()
        {
            if (Dcs == null) return;
            try
            {
                _loading = true;
                bool vr = LuaOptions.Load(Dcs.OptionsPath).Get("VR.enable") == "true";
                _usages[vr ? 1 : 0].Checked = true;
            }
            catch (Exception) { /* signalé par Analyse */ }
            finally { _loading = false; }
        }

        void Analyse()
        {
            if (_result == null) return;
            _analysis = null;
            _loading = true;
            _settings.Rows.Clear();
            _findings.Rows.Clear();
            string status = "";
            try
            {
                if (Dcs == null || Dcs.InstallDir == null)
                {
                    _headline.Text = "DCS World n'a pas été trouvé";
                    _summary.Text = "Lancez le jeu une fois, fermez-le, puis cliquez sur « Relancer l'analyse ».";
                }
                else
                {
                    _analysis = _result.Analyse(Dcs, CurrentProfile, CurrentUsage, Target);
                    int strong = _analysis.Items.Count(r => r.Impact == Impact.High), n = _analysis.Items.Count(r => r.Selected);
                    _headline.Text = n == 0 ? "Vos réglages correspondent déjà à ce profil" : n + (n == 1 ? " réglage conseillé" : " réglages conseillés") + (strong > 0 ? ", dont " + strong + " à fort impact" : "");
                    _summary.Text = _analysis.Summary;
                    foreach (var r in _analysis.Items)
                    {
                        int i = _settings.Rows.Add(r.Selected, r.Label, r.CurrentText, r.ProposedText, Report.ImpactName(r.Impact), r.Reason);
                        _settings.Rows[i].Tag = r;
                    }
                    status = "DCS " + Dcs.Version + ". Rien n'est modifié tant que vous ne cliquez pas sur « Optimiser DCS ».";
                }
            }
            catch (Exception e) { _headline.Text = "Lecture des réglages DCS impossible"; _summary.Text = e.Message; }
            ShowHardware();

            var findings = Advisor.Check(_result.Pc, Dcs);
            Finding update;
            if (Dcs != null && _result.Updates.TryGetValue(Dcs.ConfigDir, out update)) findings.Insert(0, update);
            string[] names = { "Correct", "À savoir", "Conseillé", "Important" };
            foreach (var f in findings)
            {
                int i = _findings.Rows.Add(names[(int)f.Severity], f.Title, f.Detail, f.ActionLabel ?? "");
                _findings.Rows[i].Tag = f;
                if (f.Severity == Severity.Important) _findings.Rows[i].Cells[0].Style.ForeColor = _findings.Rows[i].Cells[0].Style.SelectionForeColor = Accent;
            }
            _settings.ClearSelection();
            _findings.ClearSelection();
            int important = findings.Count(f => f.Severity >= Severity.Advice);
            _views[Settings].Text = "Réglages DCS (" + (_analysis == null ? 0 : _analysis.Items.Count(r => r.Selected)) + ")";
            _views[Pc].Text = "PC et Windows (" + important + ")";
            _pcHint.Text = important == 0 ? "Rien d'urgent sur ce PC." : important == 1 ? "1 point à revoir. Rien ne change sans votre accord." : important + " points à revoir. Rien ne change sans votre accord.";
            _seePc.Visible = important > 0;
            _seeSettings.Visible = _analysis != null && _analysis.Items.Count > 0;
            if (_result.Errors.Count > 0) status += "  Non détecté : " + string.Join(", ", _result.Errors.ToArray()) + ".";
            _status.Text = status;
            _loading = false;
            FillPresets(null);
            RefreshButtons();
            RefreshPages();
        }

        void ShowView()
        {
            int view = Array.FindIndex(_views, r => r.Checked);
            for (int i = 0; i < _pages.Length; i++) _pages[i].Visible = i == view;
            _apply.Visible = view == Home || view == Settings;
            _undo.Visible = view == Home || view == Settings || view == Presets;
        }

        void CheckAll(bool on)
        {
            foreach (DataGridViewRow r in _settings.Rows) r.Cells[0].Value = on;
        }

        void RefreshButtons()
        {
            int n = _analysis == null ? 0 : _analysis.Items.Count(r => r.Selected);
            _apply.Text = n == 0 ? "Optimiser DCS" : "Optimiser DCS (" + n + (n == 1 ? " réglage)" : " réglages)");
            _all.Enabled = _none.Enabled = _analysis != null && _analysis.Items.Count > 0;
            _apply.Enabled = n > 0;
            _undo.Enabled = Ready && NewApplier().LastBackup() != null;
            _cache.Enabled = Ready && Dcs.ShaderCacheMb > 0;
            _report.Enabled = _result != null;
            RefreshPresetButtons();
        }

        // ---------------------------------------------------------------- Actions

        Applier NewApplier() { return new Applier(Dcs, ScanResult.BackupRoot); }

        /// <summary>DCS réécrit options.lua en se fermant : toute modification faite pendant qu'il tourne serait perdue.</summary>
        void Change(Func<string> work)
        {
            if (Scanner.DcsIsRunning()) { Tell("Fermez DCS et son lanceur, puis recommencez.", MessageBoxIcon.Warning); return; }
            string message;
            try { message = work(); }
            catch (Exception e) { Tell(e.Message, MessageBoxIcon.Error); Analyse(); return; }
            Analyse();
            _status.Text = message;
        }

        void Tell(string text, MessageBoxIcon icon) { MessageBox.Show(this, text, "Loucetios", MessageBoxButtons.OK, icon); }

        void Apply()
        {
            Change(() =>
            {
                var chosen = _analysis.Items.Where(r => r.Selected).ToList();
                NewApplier().Apply(chosen);
                return chosen.Count + " réglage(s) appliqué(s). Lancez DCS pour voir le résultat. Vous pouvez tout annuler ici.";
            });
        }

        void Undo()
        {
            Change(() =>
            {
                int skipped, n = NewApplier().Undo(out skipped);
                return n + " réglage(s) rétabli(s)." + (skipped > 0 ? " " + skipped + " modifié(s) depuis dans DCS, laissé(s) tel(s) quel(s)." : "");
            });
        }

        // ---------------------------------------------------------------- Presets

        bool Ready { get { return Dcs != null && Dcs.InstallDir != null && _analysis != null; } }
        Preset SelectedPreset { get { return _presets.SelectedRows.Count == 1 ? (Preset)_presets.SelectedRows[0].Tag : null; } }

        void RefreshPresetButtons()
        {
            bool one = SelectedPreset != null;
            _saveCurrent.Enabled = Ready;
            _saveProposal.Enabled = Ready && _analysis.Items.Any(r => r.Selected);
            _import.Enabled = true;
            _load.Enabled = one && Ready;
            _rename.Enabled = _delete.Enabled = _export.Enabled = _copyCode.Enabled = one;
            _situations.Enabled = Ready;
            _pasteCode.Enabled = true;
        }

        void FillPresets(string select)
        {
            _presets.Rows.Clear();
            var all = _store.List();
            var options = Ready ? LuaOptions.Load(Dcs.OptionsPath) : null;
            var schema = Ready ? ScanResult.SchemaOf(Dcs) : null;
            foreach (var p in all)
            {
                int n = options == null ? -1 : PresetStore.Compare(p, options, schema).Count;
                int i = _presets.Rows.Add(p.Name, p.Saved.ToString("dd/MM/yyyy HH:mm"), n < 0 ? "" : n == 0 ? "Identique" : n == 1 ? "1 réglage différent" : n + " réglages différents");
                _presets.Rows[i].Tag = p;
            }
            _presets.ClearSelection();
            foreach (DataGridViewRow r in _presets.Rows)
                if (((Preset)r.Tag).Name == select) r.Selected = true;
            _views[Presets].Text = "Mes presets (" + all.Count + ")";
            RefreshPresetButtons();
        }

        /// <summary>Exécute une action sur les presets, affiche l'erreur éventuelle et recharge la liste.</summary>
        void OnPresets(Func<string> work, string message)
        {
            try
            {
                FillPresets(work());
                _status.Text = message;
            }
            catch (Exception e) { Tell(e.Message, MessageBoxIcon.Error); }
        }

        bool Confirm(string text) { return MessageBox.Show(this, text, "Loucetios", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK; }

        void SavePreset(bool proposal)
        {
            string name = AskName("Nom du preset", proposal ? Report.ProfileName(CurrentProfile) : "");
            if (name == null) return;
            if (_store.Find(name) != null && !Confirm("Le preset « " + name + " » existe déjà. Le remplacer ?")) return;
            OnPresets(() => _store.Save(name, LuaOptions.Load(Dcs.OptionsPath), ScanResult.SchemaOf(Dcs), proposal ? _analysis.Items.Where(r => r.Selected) : null).Name, "Preset « " + name + " » enregistré.");
        }

        void LoadPreset()
        {
            var p = SelectedPreset;
            Change(() =>
            {
                var changes = PresetStore.Compare(p, LuaOptions.Load(Dcs.OptionsPath), ScanResult.SchemaOf(Dcs));
                if (changes.Count == 0) return "Vos réglages sont déjà ceux de « " + p.Name + " ».";
                NewApplier().Apply(changes);
                return "Preset « " + p.Name + " » appliqué : " + changes.Count + " réglage(s) modifié(s). L'ancien fichier est sauvegardé.";
            });
        }

        void RenamePreset()
        {
            var p = SelectedPreset;
            string name = AskName("Nouveau nom", p.Name);
            if (name != null) OnPresets(() => { _store.Rename(p, name); return p.Name; }, "Preset renommé.");
        }

        void DeletePreset()
        {
            var p = SelectedPreset;
            if (Confirm("Supprimer le preset « " + p.Name + " » ?")) OnPresets(() => { _store.Delete(p); return null; }, "Preset supprimé. Vos réglages DCS n'ont pas changé.");
        }

        void ImportPreset()
        {
            using (var d = new OpenFileDialog { Filter = "Preset Loucetios|*" + PresetStore.Extension })
                if (d.ShowDialog(this) == DialogResult.OK) OnPresets(() => _store.Import(d.FileName).Name, "Preset importé, sans sa définition d'écran. Rien n'est encore appliqué.");
        }

        void ExportPreset()
        {
            var p = SelectedPreset;
            string file = string.Join("_", p.Name.Split(Path.GetInvalidFileNameChars())) + PresetStore.Extension;
            using (var d = new SaveFileDialog { FileName = file, Filter = "Preset Loucetios|*" + PresetStore.Extension })
                if (d.ShowDialog(this) == DialogResult.OK) OnPresets(() => { _store.Export(p, d.FileName); return p.Name; }, "Preset enregistré dans un fichier à partager.");
        }

        string AskName(string title, string initial) { return Ask(title, initial, "Enregistrer", 60, PresetStore.CleanName); }

        string Ask(string title, string initial, string button, int max, Func<string, string> clean)
        {
            using (var f = new Form { Text = title, Font = Body, BackColor = Back, ForeColor = Ink, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(400, 110), ShowInTaskbar = false })
            {
                var box = new TextBox { Text = initial, MaxLength = max, Left = 16, Top = 16, Width = 368, BackColor = Surface, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle };
                var ok = Action(button, true, () => { });
                ok.DialogResult = DialogResult.OK;
                ok.Location = new Point(16, 56);
                ok.Enabled = initial.Length > 0;
                box.TextChanged += (s, e) => ok.Enabled = clean(box.Text).Length > 0;
                f.Icon = Icon;
                f.Controls.Add(box);
                f.Controls.Add(ok);
                f.AcceptButton = ok;
                return f.ShowDialog(this) == DialogResult.OK ? clean(box.Text) : null;
            }
        }

        void ClearCache()
        {
            if (MessageBox.Show(this, "Vider le cache de shaders de DCS (" + Dcs.ShaderCacheMb.ToString("0") + " Mo) ?\n\nDCS le recrée tout seul. Le prochain chargement sera plus long.", "Loucetios", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            Change(() =>
            {
                int n = NewApplier().ClearShaderCache();
                Dcs.ShaderCacheMb = 0;
                Dcs.ShaderCacheOlderThanGame = false;
                return n + " fichiers de cache supprimés.";
            });
        }

        void Export()
        {
            using (var d = new SaveFileDialog { FileName = "Loucetios-rapport.txt", Filter = "Fichier texte|*.txt" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(d.FileName, _result.ReportText(Dcs, CurrentUsage), new UTF8Encoding(true));
                    _status.Text = "Rapport enregistré. Il ne contient ni votre nom, ni vos dossiers.";
                }
                catch (Exception e) { Tell(e.Message, MessageBoxIcon.Error); }
            }
        }

        void Open(string uri)
        {
            if (string.IsNullOrEmpty(uri)) return;
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
            catch (Exception e) { Tell(e.Message, MessageBoxIcon.Error); }
        }
    }
}
