using static Loucetios.Core.Lang;
using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Loucetios.Core;
using Loucetios.Windows;

namespace Loucetios.UI
{
    /// <summary>Page Auto-test : un clic, et Loucetios cherche lui-même les meilleures options dans DCS.</summary>
    public sealed partial class MainForm
    {
        readonly DataGridView _tests = Grid();
        readonly Label _autoText = Caption("", Body, Muted), _autoResult = Caption("", Theme.Strong, Ink), _autoStep = Caption("", Body, Accent), _autoLoads = Caption("", Body, Ink);
        Button _auto, _battery, _stopAuto;
        BackgroundWorker _testing;
        AutoRun _run;
        DateTime _autoStart;

        static string AutoState { get { return ScanResult.Data("auto-test.tsv"); } }

        Control BuildAuto()
        {
            _tests.Columns.AddRange(Column(T("Réglage"), 34), Column(T("Essai"), 30), Column(T("Effet mesuré"), 18, 106), Column(T("Décision"), 18, 106));
            _autoText.Text = T("Un clic suffit. Loucetios lance DCS, essaie les options graphiques sur une courte scène, garde celles qui comptent, ferme DCS et applique le résultat. Le profil et l'objectif de l'accueil guident la recherche.")
                + "\n" + T("L'auto-test dure environ 20 à 40 minutes. La batterie complète mesure aussi DCS avec 131, 361 et 811 unités, et choisit les options en forte charge : comptez 1 h à 1 h 30.")
                + "\n" + T("Ne touchez pas au PC pendant le test. DCS doit se connecter seul, sans demander de mot de passe.");
            foreach (var l in new[] { _autoText, _autoResult, _autoStep, _autoLoads }) l.MaximumSize = new Size(840, 0);
            return Fill(new Control[] { _autoText, Row(_auto, _battery, _stopAuto), _autoStep, _autoResult, _autoLoads, _tests }, _tests);
        }

        void RefreshAuto()
        {
            _auto.Enabled = _battery.Enabled = Ready && _testing == null;
            _stopAuto.Visible = _testing != null;
        }

        /// <summary>Remet les options d'origine si un auto-test a été coupé.</summary>
        void RecoverAuto()
        {
            foreach (DcsInstall dcs in _dcs.Items)
                if (_testing == null && AutoRun.Pending(AutoState, dcs) && !Scanner.DcsIsRunning())
                    try
                    {
                        NewRun(dcs, null).Restore();
                        _autoStep.Text = T("Le dernier auto-test avait été interrompu. Vos options d'origine sont remises en place.");
                    }
                    catch (Exception e) { Tell(e.Message, MessageBoxIcon.Warning); }
        }

        static AutoRun NewRun(DcsInstall dcs, Action<string> tell)
        {
            var missions = new[] { "autotest.miz", "autotest_1.miz", "autotest_2.miz", "autotest_3.miz" }.Select(name =>
            {
                using (var s = typeof(MainForm).Assembly.GetManifestResourceStream(name))
                using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
            }).ToArray();
            return new AutoRun(dcs, AutoState, ScanResult.Script("autotest.lua"), missions, new Applier(dcs, ScanResult.BackupRoot), tell);
        }

        void StartAuto(bool full)
        {
            if (Scanner.DcsIsRunning()) { Tell(T("Fermez DCS et son lanceur, puis recommencez."), MessageBoxIcon.Warning); return; }
            string blocked = AutoRun.Blocked(Dcs, CurrentUsage);
            if (blocked != null) { Tell(blocked, MessageBoxIcon.Information); return; }

            var dcs = Dcs;
            int target = _analysis.TargetFps;
            AutoTest test;
            LuaOptions options;
            var worker = new BackgroundWorker { WorkerReportsProgress = true };
            try
            {
                _run = NewRun(dcs, text => worker.ReportProgress(-1, text));
                options = LuaOptions.Load(dcs.OptionsPath);
                test = new AutoTest(options, ScanResult.SchemaOf(dcs), _result.Pc.GpuName, CurrentProfile, target, full, _run.Measure, (done, total) => worker.ReportProgress(done, total));
            }
            catch (Exception e) { Tell(e.Message, MessageBoxIcon.Error); return; }

            _testing = worker;
            _autoStart = DateTime.Now;
            _tests.Rows.Clear();
            _autoResult.Text = _autoLoads.Text = "";
            string step = "", left = "";
            worker.DoWork += (s, e) => _run.Run(test, options, AutoTest.Cap(target));
            worker.ProgressChanged += (s, e) =>
            {
                if (e.ProgressPercentage < 0) step = (string)e.UserState;
                else
                {
                    int done = e.ProgressPercentage, total = (int)e.UserState;
                    left = T("Essai {0} sur {1}.", Math.Min(done + 1, total), total);
                    if (done > 1) left += T(" Encore {0} min environ.", Math.Max(1, Math.Round((DateTime.Now - _autoStart).TotalMinutes / done * (total - done))));
                    ShowTests(test, false);
                }
                _autoStep.Text = (left + " " + step).Trim();
            };
            worker.RunWorkerCompleted += (s, e) =>
            {
                worker.Dispose();
                _testing = null;
                _run = null;
                Lock(false);
                _autoStep.Text = "";
                string result;
                if (e.Error is OperationCanceledException) result = T("Auto-test arrêté. Vos options d'origine sont remises en place.");
                else if (e.Error != null) result = T("L'auto-test n'a pas abouti : {0}", e.Error.Message) + (AutoRun.Pending(AutoState, dcs) ? "" : T(" Vos options d'origine sont remises en place."));
                else result = Finish(test, dcs);
                Analyse();
                if (e.Error == null) ShowTests(test, true);
                _autoResult.Text = result;
            };
            Lock(true);
            _autoStep.Text = T("DCS démarre. Ne touchez pas au PC.");
            worker.RunWorkerAsync();
        }

        /// <summary>Rien d'autre ne doit changer les options pendant le test.</summary>
        void Lock(bool on)
        {
            foreach (var v in _views) v.Enabled = !on || v.Checked;
            _language.Enabled = _rescan.Enabled = !on;
            _stopAuto.Enabled = true;
            if (on) _undo.Enabled = false;
            RefreshAuto();
        }

        string Finish(AutoTest test, DcsInstall dcs)
        {
            string more = test.Disturbed ? T(" La vitesse du PC a varié pendant le test : fermez les autres logiciels et recommencez pour un résultat plus sûr.") : "";
            var changes = test.Result(LuaOptions.Load(dcs.OptionsPath));
            if (test.Spare) more = T(" Votre PC a de la marge dans cette scène calme. Seule la batterie complète peut relever des réglages.") + more;
            more = (test.Flat && test.Loads[0].Before != null ? T(" En forte charge, aucune option graphique ne fait gagner d'images : le processeur ou DCS limite probablement.") : "") + more;
            if (changes.Count == 0)
                return (test.AtCap ? T("DCS atteint déjà la limite du test ({0} images/s). Vos options sont gardées.", test.Before.Fps.ToString("0")) : T("Vos options actuelles sont déjà les meilleures pour ce profil : {0} images/s dans la scène de test.", test.Before.Fps.ToString("0"))) + more;
            try { new Applier(dcs, ScanResult.BackupRoot).Apply(changes); }
            catch (Exception e) { return e.Message; }
            return T("{0} réglage(s) appliqué(s). Scène de test : {1} images/s avant, {2} après. « Annuler la dernière application » remet vos options.", changes.Count, test.Before.Fps.ToString("0"), test.After.Fps.ToString("0")) + more;
        }

        void ShowTests(AutoTest test, bool final)
        {
            _tests.Rows.Clear();
            foreach (var t in test.Tweaks.Where(t => t.Measured))
            {
                double before = test.Before.Ms, percent = (before / Math.Max(0.1, before - t.Gain) - 1) * 100;
                _tests.Rows.Add(t.Label, string.Join(", ", t.Set.Select(s => Labels.Value(s.Key, test.Base[s.Key]) + " > " + Labels.Value(s.Key, s.Value))), Ltr(percent.ToString("+0.0;-0.0;0") + " %"), !final ? "" : t.Kept ? T("Changé") : T("Inchangé"));
            }
            _tests.ClearSelection();
            _autoLoads.Text = string.Join("\n", test.Loads.Select((load, i) => LoadLine(load, i == 0)).Where(line => line != null));
        }

        static string LoadLine(Load load, bool calm)
        {
            string name = calm ? T("Scène calme") : T("{0} unités", load.Units);
            if (load.Failed) return T("{0} : DCS n'a pas tenu cette charge.", name);
            if (load.Before == null) return null;
            Func<Func<Shot, double>, string> range = value => Ltr(value(load.Before).ToString("0") + (load.After == null ? "" : " > " + value(load.After).ToString("0")));
            return T("{0} : {1} images/s, 1 % bas : {2}", name, range(s => s.Fps), range(s => s.Low1));
        }
    }
}
