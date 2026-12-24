'use strict';
const vscode = require('vscode');
const { build } = require('./request');

async function copy(mode, clipboard = vscode.env.clipboard) {
    const editor = vscode.window.activeTextEditor;
    const frame = vscode.debug.activeStackItem;
    if (!editor || editor.document.languageId !== 'csharp' || !frame || frame.frameId === undefined)
        throw Error('Pause a C# debugging session and select a stack frame.');
    const range = editor.selection.isEmpty
        ? editor.document.getWordRangeAtPosition(editor.selection.active, /@?[a-zA-Z_]\w*/)
        : editor.selection;
    if (!range) throw Error('Select an HttpRequestMessage variable.');
    const name = editor.document.getText(range).trim();
    const isCurrent = () => {
        const current = vscode.debug.activeStackItem;
        return current?.session.id === frame.session.id && current.frameId === frame.frameId &&
            current.threadId === frame.threadId;
    };
    const evaluate = async expression => {
        if (!isCurrent()) throw Error('The active debug frame changed.');
        const response = await frame.session.customRequest('evaluate', {
            frameId: frame.frameId, context: 'watch', expression
        }).catch(() => null);
        return response?.result;
    };
    const command = await build(name, mode, evaluate);
    if (!isCurrent()) throw Error('The active debug frame changed.');
    await clipboard.writeText(command);
    vscode.window.setStatusBarMessage('cUrlGenerator: Copied curl to clipboard.', 3500);
}

exports.copy = copy;
exports.activate = context => {
    for (const mode of ['pretty', 'compact', 'headers', 'redact']) {
        context.subscriptions.push(vscode.commands.registerCommand('curlgenerator.' + mode, async () => {
            try { await copy(mode); }
            catch (error) { vscode.window.showErrorMessage('cUrlGenerator: ' + error.message); }
        }));
    }
};
