using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using EnvDTE;
using cUrlGenerator;
using Microsoft.VisualStudio.Shell;
using Task = System.Threading.Tasks.Task;

namespace CurlDebugger
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideMenuResource("Menus.ctmenu", 3)]
    [Guid("97af11c2-078f-48ff-a061-27ed554de714")]
    public sealed class CurlPackage : AsyncPackage
    {
        protected override async Task InitializeAsync(CancellationToken token, IProgress<ServiceProgressData> progress)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(token);
            var menu = (IMenuCommandService)await GetServiceAsync(typeof(IMenuCommandService));
            var dte = (DTE)await GetServiceAsync(typeof(DTE));
            await JoinableTaskFactory.SwitchToMainThreadAsync(token);
            var commands = new Guid("ce65faf4-b56a-4f97-b076-f00a752f4d36");
            for (int i = 0; i < 7; i++)
            {
                var mode = (CopyMode)i;
                menu.AddCommand(new MenuCommand((sender, args) => Copy(dte, mode), new CommandID(commands, 0x200 + i)));
            }
            menu.AddCommand(new MenuCommand((sender, args) => Paste(dte), new CommandID(commands, 0x207)));
        }

        private static void Paste(DTE dte)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                if (!(dte.ActiveDocument?.Selection is TextSelection selection) ||
                    !dte.ActiveDocument.Name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Open a C# source file.");
                var code = CurlParser.ToCSharp(Clipboard.GetText());
                selection.Insert(code, (int)vsInsertFlags.vsInsertFlagsContainNewText);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex is FormatException ? ex.Message : "Cannot paste into this document.", "cUrlGenerator");
            }
        }

        private static void Preview(string command)
        {
            using (var dialog = new Form { Text = "Preview Request — Review credentials before copying",
                Width = 760, Height = 460, StartPosition = FormStartPosition.CenterScreen })
            {
                var text = new TextBox { Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Both,
                    WordWrap = false, MaxLength = 0, Text = command.Replace("\r\n", "\n").Replace("\n", "\r\n") };
                var copy = new Button { Dock = DockStyle.Bottom, Text = "Copy as cURL", DialogResult = DialogResult.OK };
                dialog.Controls.Add(text);
                dialog.Controls.Add(copy);
                if (dialog.ShowDialog() == DialogResult.OK && text.TextLength > 0)
                    Clipboard.SetText(text.Text.Replace("\r\n", "\n"));
            }
        }

        private static void Copy(DTE dte, CopyMode mode)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                if (dte.Debugger.CurrentMode != dbgDebugMode.dbgBreakMode ||
                    !(dte.ActiveDocument?.Selection is TextSelection selection) ||
                    !dte.ActiveDocument.Name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Pause a C# debugging session and select a request variable.");

                var name = selection.Text.Trim();
                if (selection.IsEmpty)
                {
                    var point = selection.ActivePoint.CreateEditPoint();
                    var line = point.GetLines(point.Line, point.Line + 1);
                    var start = point.LineCharOffset - 1;
                    var end = start;
                    while (start > 0 && IsName(line[start - 1])) start--;
                    while (end < line.Length && IsName(line[end])) end++;
                    name = line.Substring(start, end - start);
                }
                var command = Request.Build(name, mode, expression =>
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    var result = dte.Debugger.GetExpression(expression, false, 5000);
                    return result != null && result.IsValidValue ? result.Value : null;
                });
                if (mode == CopyMode.Preview) { Preview(command); return; }
                Clipboard.SetText(command);
                dte.StatusBar.Text = "cUrlGenerator: Copied curl to clipboard.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex is InvalidOperationException || ex is NotSupportedException ? ex.Message : "Could not read the paused request or access the clipboard.",
                    "cUrlGenerator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static bool IsName(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '@';
    }
}
