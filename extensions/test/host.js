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
        const { copy, paste } = require(path.join(extension.extensionPath, 'extension.js'));
        for (const mode of ['pretty', 'compact', 'headers', 'redact', 'powershell', 'cmd']) {
            assert.ok(commands.includes('curlgenerator.' + mode));
            let result;
            await copy(mode, { writeText: value => { result = value; } });
            if (mode === 'cmd') result = result.replace('^&', '&');
            assert.ok(result.includes('https://example.org/items?x=1&y=2'));
            assert.equal(result.includes('Bearer demo'), mode !== 'redact');
            assert.equal(result.includes('--data-raw'), mode !== 'headers');
            assert.equal(result.includes('\n'), mode !== 'compact');
            report('Passed ' + mode);
        }
        for (const [offset, variable, expected] of [[2, 'upload', 'REPLACE_WITH_FILE_PATH'], [3, 'form', 'q=hello+world']]) {
            const col = doc.lineAt(line + offset).text.indexOf(variable);
            editor.selection = new vscode.Selection(line + offset, col, line + offset, col + variable.length);
            await copy('pretty', { writeText: value => assert.ok(value.includes(expected)) });
            report('Passed ' + variable);
        }
        assert.ok(commands.includes('curlgenerator.paste'));
        await copy('preview', { writeText: () => assert.fail() });
        report('Passed preview');
        const scratch = await vscode.workspace.openTextDocument({ language: 'csharp', content: '' });
        await vscode.window.showTextDocument(scratch);
        await paste({ readText: () => "curl https://example.org -d 'x=1'" });
        assert.ok(scratch.getText().includes('HttpMethod("POST")'));
        await vscode.commands.executeCommand('workbench.action.revertAndCloseActiveEditor');
        report('Passed paste');
    } finally {
        await vscode.debug.stopDebugging();
    }
};

function report(message) {
    console.log(message);
    if (process.env.CURL_TEST_LOG) require("node:fs").appendFileSync(process.env.CURL_TEST_LOG, message + "\n");
}
exports.run = () => test().catch(error => { report(String(error)); throw error; });
