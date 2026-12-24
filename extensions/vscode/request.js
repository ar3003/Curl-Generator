'use strict';

async function build(name, mode, evaluate) {
    if (!/^@?[a-zA-Z_]\w*(\.@?[a-zA-Z_]\w*)*$/.test(name))
        throw Error('Select a variable or a dotted member name, without calls or operators.');

    // A terminal marker detects debugger display truncation. Base64 avoids display escaping.
    async function read(member) {
        const expression = 'System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(' +
            name + '.' + member + ')) + "!"';
        const raw = await evaluate(expression);
        const match = /^"([A-Za-z0-9+/]*={0,2})!"$/.exec(raw || '');
        if (!match) throw Error('Cannot read the complete request. Check the variable, allow debugger function evaluation or try Without Body.');
        return Buffer.from(match[1], 'base64').toString('utf8');
    }

    const compact = mode === 'compact';
    const quote = value => {
        if (value.includes('\0')) throw Error('NUL characters cannot be copied to a shell command.');
        if (compact && /[\r\n]/.test(value))
            return "$'" + value.replace(/['\\]/g, '\\$&').replace(/\r/g, '\\r').replace(/\n/g, '\\n') + "'";
        return "'" + value.replace(/'/g, "'\"'\"'") + "'";
    };
    const method = await read('Method.Method');
    const url = await read('RequestUri.AbsoluteUri');
    if (!/^https?:\/\//i.test(url)) throw Error('Use an absolute HTTP or HTTPS request URI.');
    const parts = ['curl --globoff -X ' + quote(method), '--url ' + quote(url)];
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
            if (await read('Content.GetType().FullName') !== 'System.Net.Http.StringContent')
                throw Error('Only StringContent is supported. Choose Without Body for other content types.');
            headers(await read('Content.Headers.ToString()'));
            parts.push('--data-raw ' + quote(await read('Content.ReadAsStringAsync().Result')));
        } else if (empty !== 'true') throw Error('Cannot inspect request content. Try Without Body.');
    }
    return parts.join(compact ? ' ' : ' \\\n  ');
}

module.exports = { build };
