using System;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;

namespace EDDeckLinkSetup
{
    /// <summary>
    /// Lance un script PowerShell du paquet sans fenêtre et renvoie chaque ligne de sortie à l'interface.
    /// Les scripts écrivent des repères : ##STEP n, ##FR texte, ##EN texte, ##ERROR code, ##DONE n.
    /// </summary>
    internal class ScriptRunner
    {
        private readonly Control _owner;

        public ScriptRunner(Control owner)
        {
            _owner = owner;
        }

        public void Run(string scriptPath, string arguments, Action<string> onLine, Action<int> onExit)
        {
            var command = "& { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8; & '" + scriptPath.Replace("'", "''") + "' " + arguments +
                          "; exit $LASTEXITCODE }";

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -NonInteractive -Command \"" + command.Replace("\"", "\\\"") + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = System.IO.Path.GetDirectoryName(scriptPath) ?? ""
            };

            var process = new Process { StartInfo = psi, EnableRaisingEvents = true };

            DataReceivedEventHandler handler = (s, e) =>
            {
                if (e.Data == null) return;
                var line = e.Data;
                Post(() => onLine(line));
            };
            process.OutputDataReceived += handler;
            process.ErrorDataReceived += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(e.Data)) return;
                var line = "##STDERR " + e.Data;
                Post(() => onLine(line));
            };
            process.Exited += (s, e) =>
            {
                // laisse le temps aux dernières lignes d'arriver
                process.WaitForExit();
                var code = process.ExitCode;
                process.Dispose();
                Post(() => onExit(code));
            };

            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch (Exception ex)
            {
                onLine("##STDERR " + ex.Message);
                onExit(-1);
            }
        }

        private void Post(Action a)
        {
            if (_owner.IsDisposed) return;
            try
            {
                if (_owner.InvokeRequired) _owner.BeginInvoke(a);
                else a();
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }
    }
}
