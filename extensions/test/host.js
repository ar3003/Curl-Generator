const vscode = require('vscode');
const path = require('node:path');
const assert = require('node:assert/strict');

async function test() {
    report("starting");
    await vscode.extensions.getExtension("ms-dotnettools.csharp").activate();
    await new Promise(resolve => setTimeout(resolve, 4000));
    const file = vscode.Uri.file(path.join(__dirname, 'Program.cs'));
    const doc = await vscode.workspace.openTextDocument(file);
    const line = doc.getText().split('\n').findIndex(s => s.includes('// Break here'));
    try {
        await vscode.debug.startDebugging(undefined, {
            type: 'coreclr', request: 'launch', name: 'curl fixture',
            program: path.join(__dirname, 'bin/Debug/net10.0/Fixture.dll'),
            console: 'internalConsole'
        });
        for (let n = 0; n < 500 && vscode.debug.activeStackItem?.frameId === undefined; n++)
            await new Promise(resolve => setTimeout(resolve, 200));
        const frame = vscode.debug.activeStackItem;
        assert.ok(frame, 'No paused stack frame');
        const editor = await vscode.window.showTextDocument(doc);
        const column = doc.lineAt(line + 1).text.indexOf('request');
        editor.selection = new vscode.Selection(line + 1, column, line + 1, column + 7);
        const extension = vscode.extensions.getExtension('ar3003.curlgenerator');
        await extension.activate();
        const commands = await vscode.commands.getCommands();
        const { copy } = require(path.join(extension.extensionPath, 'extension.js'));
        for (const mode of ['pretty', 'compact', 'headers', 'redact']) {
            assert.ok(commands.includes('curlgenerator.' + mode));
            let result;
            await copy(mode, { writeText: value => { result = value; } });
            assert.ok(result.includes('https://example.org/items?x=1&y=2'));
            assert.equal(result.includes('Bearer demo'), mode !== 'redact');
            assert.equal(result.includes('--data-raw'), mode !== 'headers');
            assert.equal(result.includes('\n'), mode !== 'compact');
            report('Passed ' + mode);
        }
    } finally {
        await vscode.debug.stopDebugging();
    }
};

function report(message) {
    console.log(message);
    if (process.env.CURL_TEST_LOG) require("node:fs").appendFileSync(process.env.CURL_TEST_LOG, message + "\n");
}
exports.run = () => test().catch(error => { report(String(error)); throw error; });
