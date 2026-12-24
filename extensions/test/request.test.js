const test = require('node:test');
const assert = require('node:assert/strict');
const { build } = require('../vscode/request');

const encode = value => '"' + Buffer.from(value).toString('base64') + '!"';
const evaluate = expression => {
    if (expression.includes('Method.Method')) return encode('GET');
    if (expression.includes('RequestUri.AbsoluteUri')) return encode('https://example.org/');
    if (expression.includes('Headers.ToString')) return encode('X-Api-Key: secret\r\n');
    if (expression.includes('Content == null')) return 'false';
    if (expression.includes('Content.GetType')) return encode('System.Net.Http.StreamContent');
    assert.fail('Unexpected evaluation');
};

test('reject calls and operators before evaluation', async () => {
    for (const value of ['GetRequest()', 'request; x', 'array[0]'])
        await assert.rejects(build(value, 'pretty', () => assert.fail()), /Select a variable/);
});

test('refuse truncated debugger output', async () => {
    await assert.rejects(build('request', 'pretty', () => '"R0VU..."'), /complete request/);
});

test('never read streams and skip content entirely in headers mode', async () => {
    await assert.rejects(build('request', 'pretty', evaluate), /Without Body/);
    const text = await build('request', 'headers', expression => {
        assert.ok(!expression.includes('.Content'));
        return evaluate(expression);
    });
    assert.ok(!text.includes('--data-raw'));
});

test('mask API keys on a request without content', async () => {
    const text = await build('request', 'redact', expression =>
        expression.includes('Content == null') ? 'true' : evaluate(expression));
    assert.ok(text.includes('[REDACTED]') && !text.includes('secret'));
});
