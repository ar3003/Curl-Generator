'use strict';

async function build(name, mode, evaluate) {
    if (!/^@?[a-zA-Z_]\w*(\.@?[a-zA-Z_]\w*)*$/.test(name))
        throw Error('Select a variable or a dotted member name, without calls or operators.');

    // A terminal marker detects debugger display truncation. Base64 avoids display escaping.
    const access = member => member.startsWith('Content.') && member.includes('nestedContent')
        ? '((System.Net.Http.MultipartContent)' + name + '.Content).' + member.slice(8)
        : name + '.' + member;
    async function read(member) {
        const expression = 'System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(' +
            access(member) + ')) + "!"';
        const raw = await evaluate(expression);
        const match = /^"([A-Za-z0-9+/]*={0,2})!"$/.exec(raw || '');
        if (!match) throw Error('Cannot read the complete request. Check the variable, allow debugger function evaluation or try Without Body.');
        return Buffer.from(match[1], 'base64').toString('utf8');
    }

    const compact = mode === 'compact';
    const quote = value => {
        if (value.includes('\0')) throw Error('NUL characters cannot be copied to a shell command.');
        if (mode === 'powershell') {
            if (/[\u2018-\u201b]/.test(value)) throw Error('Use Bash for smart quotes.');
            return "'" + value.replace(/'/g, "''") + "'";
        }
        if (mode === 'cmd') {
            if (/[%!\r\n]/.test(value)) throw Error('Use Bash or PowerShell for %, ! or multiline values.');
            const arg = value.replace(/(\\*)("|$)/g, (_, slashes, end) => slashes.repeat(2) + (end ? '\\"' : ''));
            return ('"' + arg + '"').replace(/["^&|<>()]/g, c => '^' + c);
        }
        if (compact && /[\r\n]/.test(value))
            return "$'" + value.replace(/['\\]/g, '\\$&').replace(/\r/g, '\\r').replace(/\n/g, '\\n') + "'";
        return "'" + value.replace(/'/g, "'\"'\"'") + "'";
    };
    const method = await read('Method.Method');
    const url = await read('RequestUri.AbsoluteUri');
    if (!/^https?:\/\//i.test(url)) throw Error('Use an absolute HTTP or HTTPS request URI.');
    const exe = ['powershell', 'cmd'].includes(mode) ? 'curl.exe' : 'curl';
    const parts = [exe + ' --globoff -X ' + quote(method), '--url ' + quote(url)];
    function headers(text) {
        for (let line of text.split(/\r?\n/)) {
            if (!line || /^Content-Length:/i.test(line)) continue;
            if (!/^[\w!#$%&'*+.^_|~-]+:/.test(line)) throw Error('Invalid header format.');
            if (mode === 'redact' && /^(authorization|proxy-authorization|cookie|x-api-key|api-key):/i.test(line))
                line = line.split(':')[0] + ': [REDACTED]';
            parts.push('-H ' + quote(line));
        }
    }
    headers(await read('Headers.ToString()'));
    if (mode !== 'headers') {
        const empty = await evaluate(name + '.Content == null');
        if (empty === 'false') {
            const type = await read('Content.GetType().FullName');
            if (type === 'System.Net.Http.MultipartFormDataContent') {
                let list = 'Content._nestedContent';
                let count = await evaluate(access(list) + '.Count');
                if (!count) {
                    list = 'Content.nestedContent';
                    count = await evaluate(access(list) + '.Count');
                }
                if (!/^\d+$/.test(count) || +count < 1 || +count > 64)
                    throw Error('Cannot inspect multipart fields. Try Without Body.');
                for (let i = 0; i < +count; i++) {
                    const part = list + '[' + i + ']';
                    const disposition = part + '.Headers.ContentDisposition.';
                    const field = (await read(disposition + 'Name')).replace(/^"|"$/g, '');
                    const file = (await read(disposition + 'FileName ?? ""')).replace(/^"|"$/g, '');
                    if (!field || /[=;"\r\n]/.test(field) || /["\r\n]/.test(file)) throw Error('Invalid multipart metadata.');
                    if (file) parts.push('-F ' + quote(field + '=@"REPLACE_WITH_FILE_PATH";filename="' +
                        file.replace(/\\/g, '\\\\') + '"'));
                    else if (await read(part + '.GetType().FullName') === 'System.Net.Http.StringContent')
                        parts.push('--form-string ' + quote(field + '=' + await read(part + '.ReadAsStringAsync().Result')));
                    else throw Error('Unsupported form field. Try Without Body.');
                }
            } else if (['System.Net.Http.StringContent', 'System.Net.Http.FormUrlEncodedContent'].includes(type)) {
                headers(await read('Content.Headers.ToString()'));
                parts.push('--data-raw ' + quote(await read('Content.ReadAsStringAsync().Result')));
            } else throw Error('Unsupported request content. Try Without Body.');
        } else if (empty !== 'true') throw Error('Cannot inspect request content. Try Without Body.');
    }
    const continuation = mode === 'cmd' ? '^' : mode === 'powershell' ? '\x60' : '\\';
    return parts.join(compact ? ' ' : ' ' + continuation + '\n  ');
}

module.exports = { build };
