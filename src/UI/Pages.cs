using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Loucetios.Core;
using Loucetios.Windows;
using Microsoft.VisualBasic.FileIO;

namespace Loucetios.UI
{
    /// <summary>Pages Mesures, Mode vol, Scripts et mods, Entretien, et leurs actions.</summary>
    public sealed partial class MainForm
    {
        static readonly int[] Targets = { 0, 60, 90, 120, 144 };

        readonly ComboBox _target = new ComboBox();
        readonly DataGridView _flights = Grid(), _costs = Grid(), _scripts = Grid(), _log = Grid(), _apps = Grid(), _clean = Grid();
        readonly Chart _chart = new Chart();
        readonly Label _diagnosis = Caption("", Theme.Strong, Ink), _advice = Caption("", Body, Muted), _trialText = Caption("", Body, Muted), _live = Caption("", Body, Muted), _flightText = Caption("", Body, Muted);
        readonly CheckBox _flightPower = Check("Passer Windows en « Meilleures performances » pendant le vol"), _flightPriority = Check("Donner la priorité à DCS sur les autres logiciels");
        readonly System.Windows.Forms.Timer _clock = new System.Windows.Forms.Timer { Interval = 2000 };

        Button _measure, _refreshFlights, _trial, _stopTrial, _toggleScript, _measureScripts, _fly, _refreshApps, _windows, _undoWindows, _situations, _copyCode, _pasteCode;
        Button _cleanNow, _backup, _restore, _repair;
        Monitor _monitor;
        List<Flight> _flown = new List<Flight>();
        BackgroundWorker _flying;

        static string TrialFile { get { return ScanResult.Data("essais.tsv"); } }
        FlightMode Flying { get { return new FlightMode(ScanResult.Data("mode-vol.txt")); } }
        int Target { get { return _target.SelectedIndex < 0 ? 0 : Targets[_target.SelectedIndex]; } }

        static CheckBox Check(string text) { return new CheckBox { Text = text, Font = Body, ForeColor = Ink, AutoSize = true, Margin = new Padding(0, 0, 0, 6) }; }

        void CreatePages()
        {
            _measure = Action("Activer la mesure", true, ToggleMeasure);
            _refreshFlights = Action("Actualiser", false, RefreshPages);
            _trial = Action("Commencer la recherche guidée", false, NextTrial);
            _stopTrial = Action("Arrêter la recherche", false, StopTrial);
            _toggleScript = Action("Mettre en pause", true, ToggleScript);
            _measureScripts = Action("Mesurer le coût des scripts", false, ToggleScriptMeasure);
            _fly = Action("Lancer DCS", true, Fly);
            _refreshApps = Action("Actualiser la liste", false, FillApps);
            _windows = Action("Régler Windows pour le jeu", true, ApplyWindows);
            _undoWindows = Action("Annuler les réglages Windows", false, UndoWindows);
            _situations = Action("Créer les presets par situation", false, CreateSituations);
            _copyCode = Action("Copier le code", false, CopyCode);
            _pasteCode = Action("Importer un code", false, PasteCode);
            _cleanNow = Action("Envoyer à la Corbeille", true, Clean);
            _backup = Action("Sauvegarder commandes et réglages", false, Backup);
            _restore = Action("Restaurer une sauvegarde", false, RestoreBackup);
            _repair = Action("Réparer DCS", false, Repair);
        }

        Control TargetBox()
        {
            _target.DropDownStyle = ComboBoxStyle.DropDownList;
            _target.FlatStyle = FlatStyle.Flat;
            _target.BackColor = Surface;
            _target.ForeColor = Ink;
            _target.Width = 150;
            _target.Margin = new Padding(0, 8, 0, 0);
            foreach (int t in Targets) _target.Items.Add(t == 0 ? "Automatique" : t + " images/s");
            _target.SelectedIndex = 0;
            _target.SelectedIndexChanged += (s, e) => { if (!_loading) Analyse(); };
            var label = Caption("Objectif", Body, Muted);
            label.Margin = new Padding(18, 11, 8, 0);
            var row = Row(label, _target);
            row.Margin = new Padding(0);
            row.WrapContents = false;
            return row;
        }

        static TableLayoutPanel Split(Control left, Control right, float percent)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percent));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - percent));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Margin = new Padding(0, 0, 14, 0);
            t.Controls.Add(left);
            t.Controls.Add(right);
            return t;
        }

        /// <summary>Empile des lignes ; celles de la liste « fill » se partagent la hauteur restante.</summary>
        static TableLayoutPanel Fill(Control[] rows, params Control[] fill)
        {
            var t = Stack(rows);
            for (int i = 0; i < rows.Length; i++)
                t.RowStyles[i] = fill.Contains(rows[i]) ? new RowStyle(SizeType.Percent, 100f / fill.Length) : new RowStyle(SizeType.AutoSize);
            return t;
        }

        void BuildPages()
        {
            _flights.Columns.AddRange(Column("Vol", 22), Column("Durée", 12), Column("Images/s", 13), Column("1 % bas", 12), Column("Saccades/min", 16), Column("Écart avec le vol d'avant", 25));
            _flights.SelectionChanged += (s, e) => { if (!_loading) ShowFlight(); };
            _costs.Columns.AddRange(Column("Script", 50), Column("Par seconde", 28), Column("Pire appel", 25));
            _scripts.Columns.AddRange(Column("Script d'export", 40), Column("État", 18), Column("Coût au dernier vol mesuré", 42));
            _scripts.SelectionChanged += (s, e) => RefreshScriptButton();
            _log.Columns.AddRange(Column("Constat", 40), Column("Que faire", 60));
            _apps.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", Width = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.None });
            _apps.Columns.Add(Column("Logiciels ouverts à fermer pendant le vol", 100));
            _clean.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", Width = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.None });
            _clean.Columns.AddRange(Column("Fichiers", 45), Column("Lesquels", 40), Column("Taille", 15));
            foreach (var g in new[] { _apps, _clean })
            {
                var grid = g;
                grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
                grid.CellValueChanged += (s, e) => { if (!_loading) RefreshCareButtons(); };
            }
            _diagnosis.MaximumSize = _advice.MaximumSize = _trialText.MaximumSize = _flightText.MaximumSize = new Size(840, 0);
            _diagnosis.Margin = new Padding(0, 12, 0, 4);
            _chart.Margin = new Padding(0, 4, 0, 0);

            var detail = Split(_chart, _costs, 60);
            _pages[Measures] = Fill(new Control[] { Row(_measure, _refreshFlights, _trial, _stopTrial), _live, _trialText, _flights, _diagnosis, _advice, detail }, _flights, detail);

            _flightText.Text = "Loucetios demande aux logiciels cochés de se fermer, lance DCS, puis remet tout en place quand vous quittez le jeu. Enregistrez votre travail avant.";
            _flightPower.Checked = true;
            _pages[FlightPage] = Fill(new Control[] { _flightText, _flightPower, _flightPriority, _apps, Below(_fly, _refreshApps) }, _apps);

            _pages[Scripts] = Fill(new Control[]
            {
                Caption("Un script en pause n'est plus chargé par DCS. Le logiciel concerné ne reçoit alors plus les données du vol.", Body, Muted), _scripts, Below(_toggleScript, _measureScripts),
                Spaced("Mods et journal de DCS"), _log
            }, _scripts, _log);

            _pages[CarePage] = Fill(new Control[]
            {
                Caption("Rien n'est effacé définitivement : les fichiers cochés partent à la Corbeille.", Body, Muted), _clean, Below(_cleanNow, _cache),
                Spaced("Commandes, réglages et réparation"), Caption("La sauvegarde garde vos touches, vos vues et vos options, sans vos identifiants DCS.", Body, Muted), Row(_backup, _restore, _repair)
            }, _clean);

            _clock.Tick += (s, e) => ShowLive();
            Shown += (s, e) => StartServices();
            FormClosing += (s, e) =>
            {
                if (_flying != null && !Confirm("DCS tourne encore en mode vol. Si vous fermez Loucetios, vos logiciels et le mode d'alimentation seront remis en place au prochain lancement.")) { e.Cancel = true; return; }
                _clock.Stop();
                if (_monitor != null) _monitor.Dispose();
            };
        }

        static Label Spaced(string text)
        {
            var l = Caption(text, Theme.Heading, Ink);
            l.Margin = new Padding(0, 20, 0, 8);
            return l;
        }

        void StartServices()
        {
            _monitor = new Monitor(ScanResult.Data("mesures"));
            _clock.Start();
            FillApps();
            if (Flying.Pending && !Scanner.DcsIsRunning())
            {
                try { Flying.Restore(); _flightText.Text = "Le dernier mode vol avait été interrompu. Vos logiciels et le mode d'alimentation sont remis en place."; }
                catch (Exception e) { Tell(e.Message, MessageBoxIcon.Warning); }
            }
        }

        void DisablePages()
        {
            foreach (var b in new[] { _measure, _trial, _stopTrial, _toggleScript, _measureScripts, _fly, _windows, _undoWindows, _cleanNow, _backup, _restore, _repair }) b.Enabled = false;
        }

        // ---------------------------------------------------------------- Remplissage

        void RefreshPages()
        {
            DisablePages();
            if (!Ready) return;
            _loading = true;
            try
            {
                FillFlights();
                FillScripts();
                FillClean();
            }
            catch (Exception e) { _status.Text = e.Message; }
            _loading = false;
            ShowFlight();
            ShowTrial();
            RefreshCareButtons();
            _measure.Enabled = _backup.Enabled = _restore.Enabled = _repair.Enabled = _refreshFlights.Enabled = _refreshApps.Enabled = true;
            _fly.Enabled = _flying == null;
            try
            {
                var t = NewTweaks();
                _windows.Enabled = t.All.Any(x => !x.Done);
                _undoWindows.Enabled = t.CanUndo;
            }
            catch (Exception e) { _status.Text += "  Réglages Windows non lus (" + e.GetType().Name + ")."; }
        }

        Probes Probe { get { return ScanResult.ProbesOf(Dcs); } }

        void FillFlights()
        {
            double cap;
            LuaValue.TryNumber(LuaOptions.Load(Dcs.OptionsPath).Get("graphics.maxFPS"), out cap);
            _flown = Flights.Load(Dcs, ScanResult.Data("mesures"), _result.Pc.VramGb, cap);
            _flights.Rows.Clear();
            for (int i = 0; i < _flown.Count; i++)
            {
                var f = _flown[i];
                var before = _flown.Skip(i + 1).FirstOrDefault(x => x.Usable);
                string gap = !f.Usable ? "Trop court (moins de 1 min)" : before == null ? "" : ((f.Fps / before.Fps - 1) * 100).ToString("+0;-0;0") + " %" + (f.Mission == before.Mission ? "" : ", autre mission");
                int row = _flights.Rows.Add(f.Start.ToString("dd/MM HH:mm") + (f.Multiplayer ? ", multi" : ""), TimeSpan.FromSeconds(f.Seconds).ToString(@"h\:mm\:ss"), f.Fps.ToString("0"), f.Low1.ToString("0"), f.StuttersPerMinute.ToString("0.0"), gap);
                _flights.Rows[row].Tag = f;
            }
            _flights.ClearSelection();
            if (_flights.Rows.Count > 0) _flights.Rows[0].Selected = true;
            _views[Measures].Text = "Mesures (" + _flown.Count + ")";
            _measure.Text = Probe.FpsOn ? "Désactiver la mesure" : "Activer la mesure";
        }

        void ShowFlight()
        {
            var f = _flights.SelectedRows.Count == 1 ? _flights.SelectedRows[0].Tag as Flight : null;
            _chart.Show(f == null ? null : f.PerSecond);
            _costs.Rows.Clear();
            if (f == null)
            {
                _diagnosis.Text = "Aucun vol mesuré";
                _advice.Text = "Activez la mesure, laissez Loucetios ouvert, volez au moins une minute, puis revenez ici.";
                return;
            }
            _diagnosis.Text = f.Diagnosis;
            var temps = f.Samples.Where(s => s.GpuTemp > 0).ToList();
            _advice.Text = f.Advice + (temps.Count > 0 ? " Carte graphique : " + temps.Max(s => s.GpuTemp).ToString("0") + " °C au maximum." : "");
            foreach (var c in f.Scripts) _costs.Rows.Add(c.Name, c.MsPerSecond.ToString("0") + " ms", c.MaxMs.ToString("0") + " ms");
            if (f.Scripts.Count == 0) _costs.Rows.Add("Non mesuré pour ce vol", "", "");
            _costs.ClearSelection();
        }

        void ShowLive()
        {
            var s = _monitor == null ? null : _monitor.Last;
            string text = s == null ? "Surveillance : DCS n'est pas lancé." : "En direct : carte graphique " + Show(s.Gpu, " %") + ", " + Show(s.GpuTemp, " °C") + ", mémoire vidéo " + Show(s.VramMb < 0 ? -1 : s.VramMb / 1024, " Go") + ", mémoire vive libre " + Show(s.FreeRamMb < 0 ? -1 : s.FreeRamMb / 1024, " Go") + ".";
            if (_live.Text != text) _live.Text = text;
        }

        static string Show(double v, string unit) { return v < 0 ? "non lue" : v.ToString("0") + unit; }

        ExportScript SelectedScript { get { return _scripts.SelectedRows.Count == 1 ? _scripts.SelectedRows[0].Tag as ExportScript : null; } }

        void FillScripts()
        {
            var probe = Probe;
            var last = _flown.FirstOrDefault(f => f.Scripts.Count > 0);
            _scripts.Rows.Clear();
            foreach (var s in probe.List())
            {
                var cost = last == null ? null : last.Scripts.FirstOrDefault(c => string.Equals(c.Name, s.Name, StringComparison.OrdinalIgnoreCase));
                int i = _scripts.Rows.Add(s.Name, s.Enabled ? "Actif" : "En pause", cost == null ? "Non mesuré" : cost.MsPerSecond.ToString("0") + " ms par seconde, pire appel " + cost.MaxMs.ToString("0") + " ms");
                _scripts.Rows[i].Tag = s;
            }
            _scripts.ClearSelection();
            _measureScripts.Enabled = _scripts.Rows.Count > 0;
            _measureScripts.Text = probe.ScriptsOn ? "Arrêter la mesure des scripts" : "Mesurer le coût des scripts";
            RefreshScriptButton();

            _log.Rows.Clear();
            var findings = Core.Mods.Check(Dcs);
            string log = Path.Combine(Dcs.ConfigDir, "Logs", "dcs.log");
            if (File.Exists(log)) findings.AddRange(DcsLog.Analyse(UserFiles.SharedLines(log)));
            foreach (var f in findings.OrderByDescending(f => f.Severity))
            {
                int i = _log.Rows.Add(f.Title, f.Detail);
                if (f.Severity == Severity.Important) _log.Rows[i].Cells[0].Style.ForeColor = _log.Rows[i].Cells[0].Style.SelectionForeColor = Accent;
            }
            _log.ClearSelection();
        }

        void RefreshScriptButton()
        {
            var s = SelectedScript;
            _toggleScript.Enabled = s != null;
            _toggleScript.Text = s != null && !s.Enabled ? "Réactiver" : "Mettre en pause";
        }

        void FillApps()
        {
            var chosen = new HashSet<string>(File.Exists(AppsFile) ? File.ReadAllLines(AppsFile) : new string[0], StringComparer.OrdinalIgnoreCase);
            _apps.Rows.Clear();
            foreach (var a in FlightMode.Running())
            {
                int i = _apps.Rows.Add(chosen.Contains(a.Path), a.Title);
                _apps.Rows[i].Tag = a;
            }
            _apps.ClearSelection();
        }

        static string AppsFile { get { return ScanResult.Data("logiciels.txt"); } }

        void FillClean()
        {
            _clean.Rows.Clear();
            foreach (var g in Cleaner.Find(Dcs, DateTime.Now))
            {
                int i = _clean.Rows.Add(false, g.Name, g.Detail, g.Files.Count == 0 ? "Aucun" : g.Mb.ToString("0") + " Mo");
                _clean.Rows[i].Tag = g;
                _clean.Rows[i].Cells[0].ReadOnly = g.Files.Count == 0;
            }
            _clean.ClearSelection();
        }

        List<CleanGroup> ToClean { get { return _clean.Rows.Cast<DataGridViewRow>().Where(r => (bool)r.Cells[0].Value).Select(r => (CleanGroup)r.Tag).Where(g => g.Files.Count > 0).ToList(); } }
        void RefreshCareButtons() { _cleanNow.Enabled = Ready && ToClean.Count > 0; }

        // ---------------------------------------------------------------- Mesures

        void ToggleMeasure()
        {
            Change(() =>
            {
                bool on = !Probe.FpsOn;
                Probe.SetFps(on);
                return on ? "Mesure activée. Laissez Loucetios ouvert, volez au moins une minute, puis cliquez sur « Actualiser »." : "Mesure désactivée. Le script de Loucetios est retiré de DCS.";
            });
        }

        void ToggleScriptMeasure()
        {
            Change(() =>
            {
                bool on = !Probe.ScriptsOn;
                Probe.SetScripts(on);
                if (on && !Probe.FpsOn) Probe.SetFps(true);
                return on ? "Mesure des scripts activée. Volez au moins une minute, puis regardez la page « Mesures »." : "Mesure des scripts arrêtée.";
            });
        }

        void ToggleScript()
        {
            var s = SelectedScript;
            Change(() =>
            {
                Probe.SetEnabled(s.Key, !s.Enabled);
                return s.Enabled ? s.Name + " est en pause. Vous pouvez le réactiver ici." : s.Name + " est réactivé.";
            });
        }

        void ShowTrial()
        {
            Trials t = null;
            try { t = Trials.Load(TrialFile); } catch (Exception) { }
            var reference = _flown.FirstOrDefault(f => f.Usable);
            _stopTrial.Visible = t != null;
            _stopTrial.Enabled = true;
            if (t == null)
            {
                _trial.Text = "Commencer la recherche guidée";
                _trial.Enabled = reference != null && Probe.FpsOn && _analysis.Items.Any(r => r.Selected);
                _trialText.Text = reference == null ? "Recherche guidée : il faut d'abord un vol mesuré d'au moins une minute." : "Recherche guidée : un seul réglage change entre deux vols. Il est gardé s'il fait gagner au moins 3 %. Refaites toujours le même vol, sinon la comparaison ne vaut rien.";
                return;
            }
            var done = TrialFlight(t);
            int kept = t.Steps.Count(s => s.State == "garde"), tried = t.Steps.Count(s => s.State == "garde" || s.State == "retire");
            _trial.Text = t.Current == null ? "Essayer le réglage suivant" : "Comparer et continuer";
            _trial.Enabled = t.Current != null ? done != null : t.Next != null;
            string progress = tried + " réglage(s) essayé(s) sur " + t.Steps.Count + ", " + kept + " gardé(s). Meilleur vol : " + t.Best.ToString("0") + " images/s. ";
            _trialText.Text = progress + (t.Current != null ? "Essai en cours : " + t.Current.Label + (done == null ? ". Refaites le même vol, au moins une minute." : ". Vol mesuré : " + done.Fps.ToString("0") + " images/s.") : t.Next == null ? "Recherche terminée." : "");
        }

        Flight TrialFlight(Trials t) { return t.Current == null ? null : _flown.Where(f => f.Usable && f.Start > t.Since).OrderBy(f => f.Start).LastOrDefault(); }

        void NextTrial()
        {
            Change(() =>
            {
                var t = Trials.Load(TrialFile) ?? Trials.Start(_flown.First(f => f.Usable), Trials.Pair(_analysis.Items.Where(r => r.Selected && !r.Key.StartsWith(Autoexec.Prefix, StringComparison.Ordinal))));
                string result = "";
                if (t.Current != null)
                {
                    var s = t.Current;
                    if (t.Judge(TrialFlight(t))) result = s.Label + " gardé. ";
                    else { NewApplier().Apply(s.Changes(false)); result = s.Label + " : gain inférieur à 3 %, valeur d'origine remise. "; }
                    t.Save(TrialFile);
                }
                // Un réglage changé entre-temps par le joueur n'est plus comparable : le passer.
                while (t.Next != null && !t.Next.Fits(LuaOptions.Load(Dcs.OptionsPath))) t.Next.State = "passe";
                if (t.Next != null)
                {
                    var n = t.Next;
                    NewApplier().Apply(n.Changes(true));
                    t.Begin(n, DateTime.Now);
                    result += "Essai suivant : " + n.Label + ". Refaites le même vol.";
                }
                else result += "Recherche terminée.";
                t.Save(TrialFile);
                return result;
            });
        }

        void StopTrial()
        {
            Change(() =>
            {
                var t = Trials.Load(TrialFile);
                if (t != null && t.Current != null) NewApplier().Apply(t.Current.Changes(false));
                File.Delete(TrialFile);
                return "Recherche arrêtée. Les réglages déjà gardés restent en place.";
            });
        }

        // ---------------------------------------------------------------- Mode vol

        void Fly()
        {
            if (Scanner.DcsIsRunning()) { Tell("DCS est déjà lancé.", MessageBoxIcon.Information); return; }
            var close = _apps.Rows.Cast<DataGridViewRow>().Where(r => (bool)r.Cells[0].Value).Select(r => ((FlightMode.App)r.Tag).Path).ToList();
            bool power = _flightPower.Checked, priority = _flightPriority.Checked;
            var dcs = Dcs;
            var mode = Flying;
            try { Directory.CreateDirectory(ScanResult.Data("")); File.WriteAllLines(AppsFile, close); } catch (IOException) { }
            _flying = new BackgroundWorker { WorkerReportsProgress = true };
            _flying.DoWork += (s, e) => mode.Run(dcs, close, power, priority, text => ((BackgroundWorker)s).ReportProgress(0, text));
            _flying.ProgressChanged += (s, e) => _flightText.Text = (string)e.UserState;
            _flying.RunWorkerCompleted += (s, e) =>
            {
                _flying.Dispose();
                _flying = null;
                _flightText.Text = e.Error != null ? e.Error.Message : "DCS est fermé. Vos logiciels et le mode d'alimentation sont remis en place.";
                FillApps();
                Analyse();
            };
            _fly.Enabled = false;
            _flying.RunWorkerAsync();
        }

        // ---------------------------------------------------------------- Windows

        Tweaks NewTweaks() { return new Tweaks(ScanResult.Data("windows.tsv"), Dcs, _result.Pc.GpuPreferenceHigh != null); }

        void Do(Func<string> work)
        {
            string message;
            try { message = work(); }
            catch (Exception e) { Tell(e.Message, MessageBoxIcon.Error); return; }
            RefreshPages();
            _status.Text = message;
        }

        void ApplyWindows()
        {
            var t = NewTweaks();
            var todo = t.All.Where(x => !x.Done).ToList();
            if (!Confirm("Appliquer ces réglages Windows à votre compte ?\n\n" + string.Join("\n", todo.Select(x => "• " + x.Title + ". " + x.Detail)) + "\n\nVous pourrez les annuler ici.")) return;
            Do(() => { foreach (var x in todo) t.Apply(x); return todo.Count + " réglage(s) Windows appliqué(s)."; });
        }

        void UndoWindows() { Do(() => NewTweaks().Undo() + " réglage(s) Windows remis comme avant."); }

        // ---------------------------------------------------------------- Presets

        void CreateSituations()
        {
            var existing = Situations.Names.Where(n => _store.Find(n) != null).ToArray();
            if (existing.Length > 0 && !Confirm("Remplacer les presets " + string.Join(", ", existing) + " ?")) return;
            OnPresets(() =>
            {
                var options = LuaOptions.Load(Dcs.OptionsPath);
                var schema = ScanResult.SchemaOf(Dcs);
                foreach (string n in Situations.Names) _store.Save(n, options, schema, Situations.Analyse(n, _result.Pc, options, schema).Items.Where(r => r.Selected));
                return Situations.Names[0];
            }, "Presets Solo, Multijoueur, VR et Carte lourde créés pour ce PC. Rien n'est encore appliqué.");
        }

        void CopyCode()
        {
            var p = SelectedPreset;
            OnPresets(() => { Clipboard.SetText(PresetStore.ToCode(p)); return p.Name; }, "Code copié. Collez-le dans une discussion pour partager ce preset.");
        }

        void PasteCode()
        {
            string code = Ask("Coller le code du preset", "", "Importer", 100000, t => t.Trim());
            if (code != null) OnPresets(() => _store.ImportCode(code).Name, "Preset importé, sans sa définition d'écran. Rien n'est encore appliqué.");
        }

        // ---------------------------------------------------------------- Entretien

        void Clean()
        {
            var groups = ToClean;
            if (!Confirm("Envoyer à la Corbeille " + groups.Sum(g => g.Files.Count) + " fichier(s), " + groups.Sum(g => g.Mb).ToString("0") + " Mo ?")) return;
            Change(() =>
            {
                int n = 0;
                foreach (var f in groups.SelectMany(g => g.Files)) { FileSystem.DeleteFile(f.FullName, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin); n++; }
                return n + " fichier(s) envoyé(s) à la Corbeille.";
            });
        }

        string BackupName { get { return "DCS-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip"; } }

        void Backup()
        {
            using (var d = new SaveFileDialog { FileName = BackupName, Filter = "Sauvegarde|*.zip" })
                if (d.ShowDialog(this) == DialogResult.OK) Do(() => ConfigBackup.Create(Dcs, d.FileName) + " fichiers sauvegardés.");
        }

        void RestoreBackup()
        {
            using (var d = new OpenFileDialog { Filter = "Sauvegarde|*.zip" })
            {
                if (d.ShowDialog(this) != DialogResult.OK || !Confirm("Remplacer vos commandes et réglages actuels par ceux de cette sauvegarde ?\n\nL'état actuel est d'abord sauvegardé.")) return;
                Change(() =>
                {
                    ConfigBackup.Create(Dcs, Path.Combine(ScanResult.Data("commandes"), BackupName));
                    return ConfigBackup.Restore(Dcs, d.FileName) + " fichiers restaurés. L'état précédent est gardé dans %LOCALAPPDATA%\\Loucetios\\commandes.";
                });
            }
        }

        void Repair()
        {
            if (Scanner.DcsIsRunning()) { Tell("Fermez DCS, puis recommencez.", MessageBoxIcon.Warning); return; }
            if (!Confirm("Lancer la réparation officielle de DCS ?\n\nL'outil d'Eagle Dynamics remet les fichiers d'origine du jeu et peut télécharger des données. Les mods placés dans l'installation peuvent être retirés.")) return;
            Do(() =>
            {
                string updater = Path.Combine(Dcs.InstallDir, "bin", "DCS_updater.exe");
                var info = Dcs.IsSteam ? new ProcessStartInfo("steam://validate/223750") : new ProcessStartInfo(updater, "repair") { WorkingDirectory = Path.GetDirectoryName(updater) };
                info.UseShellExecute = true;
                Process.Start(info).Dispose();
                return "Réparation lancée. Suivez la fenêtre d'Eagle Dynamics.";
            });
        }
    }

    /// <summary>Images par seconde au fil du vol.</summary>
    sealed class Chart : Control
    {
        List<double> _values;

        public Chart()
        {
            Dock = DockStyle.Fill;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void Show(List<double> values)
        {
            _values = values;
            AccessibleName = values == null ? "Aucune mesure" : "Images par seconde, de " + values.Min().ToString("0") + " à " + values.Max().ToString("0");
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Back);
            Theme.Rounded(g, new Rectangle(0, 0, Width - 1, Height - 1), Theme.Px(8), Theme.Surface, Theme.Surface, 1);
            int pad = Theme.Px(12), axis = Theme.Px(34), head = Theme.Px(26), foot = Theme.Px(22);
            Theme.Text(g, "Images par seconde pendant le vol", Theme.Body, new Rectangle(pad, Theme.Px(6), Width - 2 * pad, head), Theme.Muted);
            var area = new Rectangle(pad + axis, head + Theme.Px(10), Width - 2 * pad - axis, Height - head - foot - Theme.Px(16));
            if (_values == null || _values.Count < 2 || area.Width < 20 || area.Height < 20) return;

            double top = Math.Max(30, Math.Ceiling(_values.Max() / 30) * 30);
            using (var line = new Pen(Theme.Line))
                for (int i = 0; i <= 2; i++)
                {
                    int y = area.Bottom - i * area.Height / 2;
                    g.DrawLine(line, area.Left, y, area.Right, y);
                    Theme.Text(g, (top * i / 2).ToString("0"), Theme.Body, new Rectangle(pad, y - Theme.Px(10), axis - Theme.Px(6), Theme.Px(20)), Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                }
            // Une colonne par pixel au plus : garder la valeur la plus basse, celle qui se remarque en vol.
            int n = Math.Min(_values.Count, area.Width);
            var points = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                int from = (int)((long)i * _values.Count / n), to = Math.Max(from + 1, (int)((long)(i + 1) * _values.Count / n));
                double low = double.MaxValue;
                for (int j = from; j < to; j++) low = Math.Min(low, _values[j]);
                points[i] = new PointF(area.Left + (float)i * area.Width / (n - 1), area.Bottom - (float)(Math.Min(low, top) / top * area.Height));
            }
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var pen = new Pen(Theme.Accent, Theme.Px(2))) g.DrawLines(pen, points);
            Theme.Text(g, "0 min", Theme.Body, new Rectangle(area.Left, area.Bottom + Theme.Px(3), Theme.Px(80), foot), Theme.Muted);
            Theme.Text(g, (_values.Count / 60.0).ToString("0.#") + " min", Theme.Body, new Rectangle(area.Right - Theme.Px(80), area.Bottom + Theme.Px(3), Theme.Px(80), foot), Theme.Muted, TextFormatFlags.Right);
        }
    }
}
