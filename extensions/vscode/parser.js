'use strict';

// Parse literal arguments only. Clipboard input never reaches a shell.
function invalid() {
    throw Error('Expected one HTTP(S) curl command. Use literal arguments, headers and inline data only.');
}

function tokens(input) {
    if (!input || input.includes('\0')) invalid();
    input = input.trim().replace(/\\\r\n/g, '\\\n');
    const words = [];
    let word = '', quote = '', started = false;
    for (let i = 0; i < input.length; i++) {
        let c = input[i];
        if (quote && c === quote) { quote = ''; continue; }
        if (quote !== "'") {
            if (c === '\\') {
                c = input[++i];
                if (!c) invalid();
                if (c === '\n') continue;
                if (quote === '"' && !'\\\"$\x60'.includes(c)) word += '\\';
            } else if (c === '$' || c === '\x60') invalid();
            else if (!quote) {
                if (c === "'" || c === '"') { quote = c; started = true; continue; }
                if (/[;&|<>()\r\n]/.test(c)) invalid();
                if (/\s/.test(c)) {
                    if (started) words.push(word);
                    word = '';
                    started = false;
                    continue;
                }
            }
        }
        started = true;
        word += c;
    }
    if (quote) invalid();
    if (started) words.push(word);
    return words;
}

function literal(value) {
    return JSON.stringify(value).replace(/[^\x20-\x7e]/g, c =>
        '\\u' + c.charCodeAt(0).toString(16).padStart(4, '0'));
}

function toCSharp(input) {
    const words = tokens(input);
    if (!['curl', 'curl.exe'].includes(words[0])) invalid();
    let url, method, body;
    const headers = [], fields = [];
    for (let i = 1; i < words.length; i++) {
        const option = words[i];
        if (['--globoff', '-g', '--compressed', '--location', '-L'].includes(option)) continue;
        if (!option.startsWith('-')) {
            if (url !== undefined) invalid();
            url = option;
            continue;
        }
        const value = words[++i];
        if (value === undefined) invalid();
        switch (option) {
            case '-X': case '--request':
                if (!/^[A-Za-z0-9_-]+$/.test(value)) invalid();
                method = value;
                break;
            case '--url':
                if (url !== undefined) invalid();
                url = value;
                break;
            case '-H': case '--header': headers.push(value); break;
            case '-b': case '--cookie':
                if (!value.includes('=')) invalid();
                headers.push('Cookie: ' + value);
                break;
            case '-u': case '--user':
                if (!value.includes(':')) invalid();
                headers.push('Authorization: Basic ' + Buffer.from(value).toString('base64'));
                break;
            case '-F': case '--form': case '--form-string': {
                const equals = value.indexOf('=');
                const name = value.slice(0, equals), data = value.slice(equals + 1);
                if (equals < 1 || /["\r\n]/.test(name)) invalid();
                if (option !== '--form-string' && /^[@<]|;/.test(data)) invalid();
                fields.push('((System.Net.Http.MultipartFormDataContent)request.Content).Add(' +
                    'new System.Net.Http.StringContent(' + literal(data) + '), ' + literal(name) + ');');
                break;
            }
            case '-d': case '--data': case '--data-binary': case '--data-raw':
                if (option !== '--data-raw' && value.startsWith('@')) invalid();
                body = body === undefined ? value : body + '&' + value;
                break;
            default: invalid();
        }
    }
    if (!/^https?:\/\//i.test(url) || !URL.canParse(url)) invalid();
    method ||= body === undefined && !fields.length ? 'GET' : 'POST';
    const code = ['var request = new System.Net.Http.HttpRequestMessage(new System.Net.Http.HttpMethod(' +
        literal(method) + '), ' + literal(url) + ');'];
    const content = [];
    let typed = false;
    for (const header of headers) {
        const match = /^([A-Za-z0-9_.-]+):([^\r\n]*)$/.exec(header);
        if (!match) invalid();
        const [, key, value] = match;
        if (/^content-length$/i.test(key)) continue;
        const isContent = /^content-/i.test(key);
        if (/^content-type$/i.test(key)) typed = true;
        (isContent ? content : code).push((isContent ? 'request.Content' : 'request') +
            '.Headers.TryAddWithoutValidation(' + literal(key) + ', ' + literal(value.trim()) + ');');
    }
    if (fields.length) {
        if (body !== undefined || content.length) invalid();
        code.push('request.Content = new System.Net.Http.MultipartFormDataContent();', ...fields);
    } else if (body !== undefined || content.length) {
        code.push('request.Content = new System.Net.Http.StringContent(' + literal(body || '') + ', System.Text.Encoding.UTF8);',
            'request.Content.Headers.ContentType = null;');
        if (!typed && body !== undefined)
            code.push('request.Content.Headers.TryAddWithoutValidation("Content-Type", "application/x-www-form-urlencoded");');
        code.push(...content);
    }
    return code.join('\n') + '\n';
}

module.exports = { toCSharp };
