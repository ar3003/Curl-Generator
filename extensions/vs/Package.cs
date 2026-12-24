using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using Task = System.Threading.Tasks.Task;

namespace CurlDebugger
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideMenuResource("Menus.ctmenu", 2)]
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
            for (int i = 0; i < 4; i++)
            {
                var mode = (CopyMode)i;
                menu.AddCommand(new MenuCommand((sender, args) => Copy(dte, mode), new CommandID(commands, 0x200 + i)));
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
                Clipboard.SetText(command);
                dte.StatusBar.Text = "cUrlGenerator: Copied curl to clipboard.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex is InvalidOperationException ? ex.Message : "Could not read the paused request or access the clipboard.",
                    "cUrlGenerator", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static bool IsName(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '@';
    }
}
