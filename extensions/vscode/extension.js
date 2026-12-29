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
    if (mode === 'preview') {
        const panel = vscode.window.createWebviewPanel('curlgenerator.preview', 'Preview Request',
            vscode.ViewColumn.Beside, { enableScripts: false, localResourceRoots: [] });
        const escaped = command.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
        panel.webview.html = '<!doctype html><meta http-equiv="Content-Security-Policy" content="default-src \'none\'">' +
            '<p>Review credentials before copying. Edit below, then select and copy the command.</p>' +
            '<textarea aria-label="Bash curl command" spellcheck="false" rows="28" cols="72">' + escaped + '</textarea>';
        return;
    }
    await clipboard.writeText(command);
    vscode.window.setStatusBarMessage('cUrlGenerator: Copied curl to clipboard.', 3500);
}

async function paste(clipboard = vscode.env.clipboard) {
    const editor = vscode.window.activeTextEditor;
    if (editor?.document.languageId !== 'csharp') throw Error('Open a C# source file.');
    const range = editor.selection;
    const version = editor.document.version;
    const code = require('./parser').toCSharp(await clipboard.readText());
    if (editor !== vscode.window.activeTextEditor || editor.document.version !== version ||
        !editor.selection.isEqual(range) || !await editor.edit(edit => edit.replace(range, code)))
        throw Error('Cannot insert C# into this document.');
}

exports.copy = copy;
exports.paste = paste;
exports.activate = context => {
    for (const mode of ['pretty', 'compact', 'headers', 'redact', 'powershell', 'cmd', 'preview', 'paste']) {
        context.subscriptions.push(vscode.commands.registerCommand('curlgenerator.' + mode, async () => {
            try { if (mode === 'paste') await paste(); else await copy(mode); }
            catch (error) { vscode.window.showErrorMessage('cUrlGenerator: ' + error.message); }
        }));
    }
};
