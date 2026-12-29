using static Loucetios.Core.Lang;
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
        readonly CheckBox _flightPower = Check(T("Passer Windows en « Meilleures performances » pendant le vol")), _flightPriority = Check(T("Donner la priorité à DCS sur les autres logiciels"));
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
            _measure = Action(T("Activer la mesure"), true, ToggleMeasure);
            _refreshFlights = Action(T("Actualiser"), false, RefreshPages);
            _trial = Action(T("Commencer la recherche guidée"), false, NextTrial);
            _stopTrial = Action(T("Arrêter la recherche"), false, StopTrial);
            _toggleScript = Action(T("Mettre en pause"), true, ToggleScript);
            _measureScripts = Action(T("Mesurer le coût des scripts"), false, ToggleScriptMeasure);
            _fly = Action(T("Lancer DCS"), true, Fly);
            _refreshApps = Action(T("Actualiser la liste"), false, FillApps);
            _windows = Action(T("Régler Windows pour le jeu"), true, ApplyWindows);
            _undoWindows = Action(T("Annuler les réglages Windows"), false, UndoWindows);
            _situations = Action(T("Créer les presets par situation"), false, CreateSituations);
            _copyCode = Action(T("Copier le code"), false, CopyCode);
            _pasteCode = Action(T("Importer un code"), false, PasteCode);
            _cleanNow = Action(T("Envoyer à la Corbeille"), true, Clean);
            _backup = Action(T("Sauvegarder commandes et réglages"), false, Backup);
            _restore = Action(T("Restaurer une sauvegarde"), false, RestoreBackup);
            _repair = Action(T("Réparer DCS"), false, Repair);
            _auto = Action(T("Lancer l'auto-test"), false, () => StartAuto(false));
            _battery = Action(T("Lancer la batterie complète"), true, () => StartAuto(true));
            _stopAuto = Action(T("Arrêter l'auto-test"), false, () => { if (_run == null) return; _run.Cancel(); _stopAuto.Enabled = false; });
        }

        Control TargetBox()
        {
            _target.DropDownStyle = ComboBoxStyle.DropDownList;
            _target.FlatStyle = FlatStyle.Flat;
            _target.BackColor = Surface;
            _target.ForeColor = Ink;
            _target.Width = 150;
            _target.Margin = new Padding(0, 8, 0, 0);
            foreach (int t in Targets) _target.Items.Add(t == 0 ? T("Automatique") : T("{0} images/s", t));
            _target.SelectedIndex = 0;
            _target.SelectedIndexChanged += (s, e) => { if (!_loading) Analyse(); };
            var label = Caption(T("Objectif"), Body, Muted);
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
            _flights.Columns.AddRange(Column(T("Vol"), 22), Column(T("Durée"), 12), Column(T("Images/s"), 13), Column(T("1 % bas"), 12), Column(T("Saccades/min"), 16), Column(T("Écart avec le vol d'avant"), 25));
            _flights.SelectionChanged += (s, e) => { if (!_loading) ShowFlight(); };
            _costs.Columns.AddRange(Column(T("Script"), 50), Column(T("Par seconde"), 28), Column(T("Pire appel"), 25));
            _scripts.Columns.AddRange(Column(T("Script d'export"), 40), Column(T("État"), 18), Column(T("Coût au dernier vol mesuré"), 42));
            _scripts.SelectionChanged += (s, e) => RefreshScriptButton();
            _log.Columns.AddRange(Column(T("Constat"), 40), Column(T("Que faire"), 60));
            _apps.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", Width = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.None });
            _apps.Columns.Add(Column(T("Logiciels ouverts à fermer pendant le vol"), 100));
            _clean.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", Width = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.None });
            _clean.Columns.AddRange(Column(T("Fichiers"), 45), Column(T("Lesquels"), 40), Column(T("Taille"), 15));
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

            _flightText.Text = T("Loucetios demande aux logiciels cochés de se fermer, lance DCS, puis remet tout en place quand vous quittez le jeu. Enregistrez votre travail avant.");
            _flightPower.Checked = true;
            _pages[FlightPage] = Fill(new Control[] { _flightText, _flightPower, _flightPriority, _apps, Below(_fly, _refreshApps) }, _apps);

            _pages[AutoPage] = BuildAuto();

            _pages[Scripts] = Fill(new Control[]
            {
                Caption(T("Un script en pause n'est plus chargé par DCS. Le logiciel concerné ne reçoit alors plus les données du vol."), Body, Muted), _scripts, Below(_toggleScript, _measureScripts),
                Spaced(T("Mods et journal de DCS")), _log
            }, _scripts, _log);

            _pages[CarePage] = Fill(new Control[]
            {
                Caption(T("Rien n'est effacé définitivement : les fichiers cochés partent à la Corbeille."), Body, Muted), _clean, Below(_cleanNow, _cache),
                Spaced(T("Commandes, réglages et réparation")), Caption(T("La sauvegarde garde vos touches, vos vues et vos options, sans vos identifiants DCS."), Body, Muted), Row(_backup, _restore, _repair)
            }, _clean);

            _clock.Tick += (s, e) => ShowLive();
            Shown += (s, e) => StartServices();
            FormClosing += (s, e) =>
            {
                if (_flying != null && !Confirm(T("DCS tourne encore en mode vol. Si vous fermez Loucetios, vos logiciels et le mode d'alimentation seront remis en place au prochain lancement."))) { e.Cancel = true; return; }
                if (_testing != null && !Confirm(T("L'auto-test est en cours. Si vous fermez Loucetios, DCS se fermera seul et vos options d'origine seront remises en place au prochain lancement de Loucetios."))) { e.Cancel = true; return; }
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
                try { Flying.Restore(); _flightText.Text = T("Le dernier mode vol avait été interrompu. Vos logiciels et le mode d'alimentation sont remis en place."); }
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
            RefreshAuto();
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
            catch (Exception e) { _status.Text += T("  Réglages Windows non lus ({0}).", e.GetType().Name); }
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
                string gap = !f.Usable ? T("Trop court (moins de 1 min)") : before == null ? "" : Ltr(((f.Fps / before.Fps - 1) * 100).ToString("+0;-0;0") + " %") + (f.Mission == before.Mission ? "" : T(", autre mission"));
                int row = _flights.Rows.Add(Ltr(f.Start.ToString("dd/MM HH:mm")) + (f.Multiplayer ? T(", multi") : ""), TimeSpan.FromSeconds(f.Seconds).ToString(@"h\:mm\:ss"), f.Fps.ToString("0"), f.Low1.ToString("0"), f.StuttersPerMinute.ToString("0.0"), gap);
                _flights.Rows[row].Tag = f;
            }
            _flights.ClearSelection();
            if (_flights.Rows.Count > 0) _flights.Rows[0].Selected = true;
            _views[Measures].Text = T("Mesures ({0})", _flown.Count);
            _measure.Text = Probe.FpsOn ? T("Désactiver la mesure") : T("Activer la mesure");
        }

        void ShowFlight()
        {
            var f = _flights.SelectedRows.Count == 1 ? _flights.SelectedRows[0].Tag as Flight : null;
            _chart.Show(f == null ? null : f.PerSecond);
            _costs.Rows.Clear();
            if (f == null)
            {
                _diagnosis.Text = T("Aucun vol mesuré");
                _advice.Text = T("Activez la mesure, laissez Loucetios ouvert, volez au moins une minute, puis revenez ici.");
                return;
            }
            _diagnosis.Text = f.Diagnosis;
            var temps = f.Samples.Where(s => s.GpuTemp > 0).ToList();
            _advice.Text = f.Advice + (temps.Count > 0 ? T(" Carte graphique : {0} °C au maximum.", temps.Max(s => s.GpuTemp).ToString("0")) : "");
            foreach (var c in f.Scripts) _costs.Rows.Add(c.Name, T("{0} ms", c.MsPerSecond.ToString("0")), T("{0} ms", c.MaxMs.ToString("0")));
            if (f.Scripts.Count == 0) _costs.Rows.Add(T("Non mesuré pour ce vol"), "", "");
            _costs.ClearSelection();
        }

        void ShowLive()
        {
            var s = _monitor == null ? null : _monitor.Last;
            string text = s == null ? T("Surveillance : DCS n'est pas lancé.") : T("En direct : carte graphique {0}, {1}, mémoire vidéo {2}, mémoire vive libre {3}.", Show(s.Gpu, " %"), Show(s.GpuTemp, " °C"), Show(s.VramMb < 0 ? -1 : s.VramMb / 1024, T(" Go")), Show(s.FreeRamMb < 0 ? -1 : s.FreeRamMb / 1024, T(" Go")));
            if (_live.Text != text) _live.Text = text;
        }

        static string Show(double v, string unit) { return v < 0 ? T("non lue") : Ltr(v.ToString("0") + unit); }

        ExportScript SelectedScript { get { return _scripts.SelectedRows.Count == 1 ? _scripts.SelectedRows[0].Tag as ExportScript : null; } }

        void FillScripts()
        {
            var probe = Probe;
            var last = _flown.FirstOrDefault(f => f.Scripts.Count > 0);
            _scripts.Rows.Clear();
            foreach (var s in probe.List())
            {
                var cost = last == null ? null : last.Scripts.FirstOrDefault(c => string.Equals(c.Name, s.Name, StringComparison.OrdinalIgnoreCase));
                int i = _scripts.Rows.Add(s.Name, s.Enabled ? T("Actif") : T("En pause"), cost == null ? T("Non mesuré") : T("{0} ms par seconde, pire appel {1} ms", cost.MsPerSecond.ToString("0"), cost.MaxMs.ToString("0")));
                _scripts.Rows[i].Tag = s;
            }
            _scripts.ClearSelection();
            _measureScripts.Enabled = _scripts.Rows.Count > 0 || probe.ScriptsOn;
            _measureScripts.Text = probe.ScriptsOn ? T("Arrêter la mesure des scripts") : T("Mesurer le coût des scripts");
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
            _toggleScript.Text = s != null && !s.Enabled ? T("Réactiver") : T("Mettre en pause");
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
                int i = _clean.Rows.Add(false, g.Name, g.Detail, g.Files.Count == 0 ? T("Aucun") : T("{0} Mo", g.Mb.ToString("0")));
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
                return on ? T("Mesure activée. Laissez Loucetios ouvert, volez au moins une minute, puis cliquez sur « Actualiser ».") : T("Mesure désactivée. Le script de Loucetios est retiré de DCS.");
            });
        }

        void ToggleScriptMeasure()
        {
            Change(() =>
            {
                bool on = !Probe.ScriptsOn;
                Probe.SetScripts(on);
                if (on && !Probe.FpsOn) Probe.SetFps(true);
                return on ? T("Mesure des scripts activée. Volez au moins une minute, puis regardez la page « Mesures ».") : T("Mesure des scripts arrêtée.");
            });
        }

        void ToggleScript()
        {
            var s = SelectedScript;
            Change(() =>
            {
                Probe.SetEnabled(s.Key, !s.Enabled);
                return s.Enabled ? T("{0} est en pause. Vous pouvez le réactiver ici.", s.Name) : T("{0} est réactivé.", s.Name);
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
                _trial.Text = T("Commencer la recherche guidée");
                _trial.Enabled = reference != null && Probe.FpsOn && _analysis.Items.Any(r => r.Selected);
                _trialText.Text = reference == null ? T("Recherche guidée : il faut d'abord un vol mesuré d'au moins une minute.") : T("Recherche guidée : un seul réglage change entre deux vols. Il est gardé s'il fait gagner au moins 3 %. Refaites toujours le même vol, sinon la comparaison ne vaut rien.");
                return;
            }
            var done = TrialFlight(t);
            int kept = t.Steps.Count(s => s.State == "garde"), tried = t.Steps.Count(s => s.State == "garde" || s.State == "retire");
            _trial.Text = t.Current == null ? T("Essayer le réglage suivant") : T("Comparer et continuer");
            _trial.Enabled = t.Current != null ? done != null : t.Next != null;
            string progress = T("{0} réglage(s) essayé(s) sur {1}, {2} gardé(s). Meilleur vol : {3} images/s. ", tried, t.Steps.Count, kept, t.Best.ToString("0"));
            _trialText.Text = progress + (t.Current != null ? T("Essai en cours : {0}.{1}", t.Current.Label, done == null ? T(" Refaites le même vol, au moins une minute.") : T(" Vol mesuré : {0} images/s.", done.Fps.ToString("0"))) : t.Next == null ? T("Recherche terminée.") : "");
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
                    if (!s.Holds(LuaOptions.Load(Dcs.OptionsPath))) { s.State = "passe"; result = T("{0} a changé entre-temps : essai abandonné, votre valeur est gardée. ", s.Label); }
                    else if (t.Judge(TrialFlight(t))) result = T("{0} gardé. ", s.Label);
                    else { NewApplier().Apply(s.Changes(false)); result = T("{0} : gain inférieur à 3 %, valeur d'origine remise. ", s.Label); }
                    t.Save(TrialFile);
                }
                // Un réglage changé entre-temps par le joueur n'est plus comparable : le passer.
                while (t.Next != null && !t.Next.Fits(LuaOptions.Load(Dcs.OptionsPath))) t.Next.State = "passe";
                if (t.Next != null)
                {
                    var n = t.Next;
                    NewApplier().Apply(n.Changes(true));
                    t.Begin(n, DateTime.Now);
                    result += T("Essai suivant : {0}. Refaites le même vol.", n.Label);
                }
                else result += T("Recherche terminée.");
                t.Save(TrialFile);
                return result;
            });
        }

        void StopTrial()
        {
            Change(() =>
            {
                var t = Trials.Load(TrialFile);
                // Si le joueur a changé ce réglage depuis, sa valeur est gardée.
                if (t != null && t.Current != null && t.Current.Holds(LuaOptions.Load(Dcs.OptionsPath))) NewApplier().Apply(t.Current.Changes(false));
                File.Delete(TrialFile);
                return T("Recherche arrêtée. Les réglages déjà gardés restent en place.");
            });
        }

        // ---------------------------------------------------------------- Mode vol

        void Fly()
        {
            if (Scanner.DcsIsRunning()) { Tell(T("DCS est déjà lancé."), MessageBoxIcon.Information); return; }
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
                _language.Enabled = true;
                _flightText.Text = e.Error != null ? e.Error.Message : T("DCS est fermé. Vos logiciels et le mode d'alimentation sont remis en place.");
                FillApps();
                Analyse();
            };
            _fly.Enabled = _language.Enabled = false;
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
            if (!Confirm(T("Appliquer ces réglages Windows à votre compte ?\n\n{0}\n\nVous pourrez les annuler ici.", string.Join("\n", todo.Select(x => "• " + x.Title + ". " + x.Detail))))) return;
            Do(() => { foreach (var x in todo) t.Apply(x); return T("{0} réglage(s) Windows appliqué(s).", todo.Count); });
        }

        void UndoWindows() { Do(() => T("{0} réglage(s) Windows remis comme avant.", NewTweaks().Undo())); }

        // ---------------------------------------------------------------- Presets

        void CreateSituations()
        {
            var existing = Situations.Names.Select(n => T(n)).Where(n => _store.Find(n) != null).ToArray();
            if (existing.Length > 0 && !Confirm(T("Remplacer les presets {0} ?", string.Join(", ", existing)))) return;
            OnPresets(() =>
            {
                var options = LuaOptions.Load(Dcs.OptionsPath);
                var schema = ScanResult.SchemaOf(Dcs);
                foreach (string n in Situations.Names) _store.Save(T(n), options, schema, Situations.Analyse(n, _result.Pc, options, schema).Items.Where(r => r.Selected));
                return T(Situations.Names[0]);
            }, T("Presets Solo, Multijoueur, VR et Carte lourde créés pour ce PC. Rien n'est encore appliqué."));
        }

        void CopyCode()
        {
            var p = SelectedPreset;
            OnPresets(() => { Clipboard.SetText(PresetStore.ToCode(p)); return p.Name; }, T("Code copié. Collez-le dans une discussion pour partager ce preset."));
        }

        void PasteCode()
        {
            string code = Ask(T("Coller le code du preset"), "", T("Importer"), 100000, t => t.Trim());
            if (code != null) OnPresets(() => _store.ImportCode(code).Name, T("Preset importé, sans sa définition d'écran. Rien n'est encore appliqué."));
        }

        // ---------------------------------------------------------------- Entretien

        void Clean()
        {
            var groups = ToClean;
            if (!Confirm(T("Envoyer à la Corbeille {0} fichier(s), {1} Mo ?", groups.Sum(g => g.Files.Count), groups.Sum(g => g.Mb).ToString("0")))) return;
            Change(() =>
            {
                int n = 0;
                foreach (var f in groups.SelectMany(g => g.Files)) { FileSystem.DeleteFile(f.FullName, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin); n++; }
                return T("{0} fichier(s) envoyé(s) à la Corbeille.", n);
            });
        }

        string BackupName { get { return "DCS-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip"; } }

        void Backup()
        {
            using (var d = new SaveFileDialog { FileName = BackupName, Filter = T("Sauvegarde|*.zip") })
                if (d.ShowDialog(this) == DialogResult.OK) Do(() => T("{0} fichiers sauvegardés.", ConfigBackup.Create(Dcs, d.FileName)));
        }

        void RestoreBackup()
        {
            using (var d = new OpenFileDialog { Filter = T("Sauvegarde|*.zip") })
            {
                if (d.ShowDialog(this) != DialogResult.OK || !Confirm(T("Remplacer vos commandes et réglages actuels par ceux de cette sauvegarde ?\n\nL'état actuel est d'abord sauvegardé."))) return;
                Change(() =>
                {
                    ConfigBackup.Create(Dcs, Path.Combine(ScanResult.Data("commandes"), BackupName));
                    return T("{0} fichiers restaurés. L'état précédent est gardé dans %LOCALAPPDATA%\\Loucetios\\commandes.", ConfigBackup.Restore(Dcs, d.FileName));
                });
            }
        }

        void Repair()
        {
            if (Scanner.DcsIsRunning()) { Tell(T("Fermez DCS, puis recommencez."), MessageBoxIcon.Warning); return; }
            if (!Confirm(T("Lancer la réparation officielle de DCS ?\n\nL'outil d'Eagle Dynamics remet les fichiers d'origine du jeu et peut télécharger des données. Les mods placés dans l'installation peuvent être retirés."))) return;
            Do(() =>
            {
                string updater = Path.Combine(Dcs.InstallDir, "bin", "DCS_updater.exe");
                var info = Dcs.IsSteam ? new ProcessStartInfo("steam://validate/223750") : new ProcessStartInfo(updater, "repair") { WorkingDirectory = Path.GetDirectoryName(updater) };
                info.UseShellExecute = true;
                using (Process.Start(info)) { } // null quand Steam est déjà ouvert
                return T("Réparation lancée. Suivez la fenêtre d'Eagle Dynamics.");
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
            AccessibleName = values == null ? T("Aucune mesure") : T("Images par seconde, de {0} à {1}", values.Min().ToString("0"), values.Max().ToString("0"));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Back);
            Theme.Rounded(g, new Rectangle(0, 0, Width - 1, Height - 1), Theme.Px(8), Theme.Surface, Theme.Surface, 1);
            int pad = Theme.Px(12), axis = Theme.Px(34), head = Theme.Px(26), foot = Theme.Px(22);
            Theme.Text(g, T("Images par seconde pendant le vol"), Theme.Body, new Rectangle(pad, Theme.Px(6), Width - 2 * pad, head), Theme.Muted);
            var area = new Rectangle(pad + axis, head + Theme.Px(10), Width - 2 * pad - axis, Height - head - foot - Theme.Px(16));
            if (_values == null || _values.Count < 2 || area.Width < 20 || area.Height < 20) return;

            double top = Math.Max(30, Math.Ceiling(_values.Max() / 30) * 30);
            using (var line = new Pen(Theme.Line))
                for (int i = 0; i <= 2; i++)
                {
                    int y = area.Bottom - i * area.Height / 2;
                    g.DrawLine(line, area.Left, y, area.Right, y);
                    Theme.Draw(g, (top * i / 2).ToString("0"), Theme.Body, new Rectangle(pad, y - Theme.Px(10), axis - Theme.Px(6), Theme.Px(20)), Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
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
            Theme.Draw(g, T("0 min"), Theme.Body, new Rectangle(area.Left, area.Bottom + Theme.Px(3), Theme.Px(80), foot), Theme.Muted);
            Theme.Draw(g, T("{0} min", (_values.Count / 60.0).ToString("0.#")), Theme.Body, new Rectangle(area.Right - Theme.Px(80), area.Bottom + Theme.Px(3), Theme.Px(80), foot), Theme.Muted, TextFormatFlags.Right);
        }
    }
}
