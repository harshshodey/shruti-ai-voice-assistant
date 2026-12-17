import test from 'node:test';
import assert from 'node:assert/strict';
import { once } from 'node:events';
import { createTtsServer, decodeAudio, VOICE } from './server.mjs';

function ndjson(lines, split = 7) {
  const bytes = Buffer.from(lines);
  return new ReadableStream({ start(c) {
    for (let i = 0; i < bytes.length; i += split) c.enqueue(bytes.subarray(i, i + split));
    c.close();
  } });
}
const audioLine = bytes => JSON.stringify({ result: { audioContent: Buffer.from(bytes).toString('base64') } });
async function withServer(options, run) {
  const server = createTtsServer({ logImpl: () => {}, ...options }); server.listen(0, '127.0.0.1'); await once(server, 'listening');
  try { await run('http://127.0.0.1:' + server.address().port); }
  finally { server.closeAllConnections(); await new Promise(resolve => server.close(resolve)); }
}
const headers = { 'Content-Type': 'application/json', 'X-Shruti-Client': 'winforms-v1' };
test('private inbox speech cannot use the cloud voice', async () => {
  let calls = 0;
  await withServer({apiKey:'test',fetchImpl:async()=>{calls++;throw Error('unexpected');}},async url=>{
    const r=await fetch(url+'/tts-local',{method:'POST',headers,body:JSON.stringify({text:'sample'})});
    assert.equal(r.status,403);
    assert.equal(calls,0);
  });
});
const post = (url, text, options = {}) => fetch(url + '/tts', { method: 'POST', headers, body: JSON.stringify({ text }), ...options });

test('NDJSON tolerates split bytes, CRLF, metadata, and final line without newline', async () => {
  const chunks = [];
  for await (const bytes of decodeAudio(ndjson(audioLine('first') + '\r\n' + '{"result":{"usage":{}}}\n' + audioLine('last')))) chunks.push(bytes);
  assert.equal(Buffer.concat(chunks).toString(), 'firstlast');
});
test('invalid JSON, invalid base64, in-stream errors, and empty audio fail', async () => {
  for (const line of ['{bad}', '{"result":{"audioContent":"%%%="}}', '{"error":{"message":"do not leak"}}', '{"result":{"usage":{}}}']) {
    await assert.rejects(async () => { for await (const unused of decodeAudio(ndjson(line))) {} });
  }
});
test('server uses exact voice configuration and keeps the credential server-side', async () => {
  await withServer({ apiKey: 'test-only-credential', fetchImpl: async (url, options) => {
    assert.equal(url, 'https://api.inworld.ai/tts/v1/voice:stream');
    assert.equal(options.headers.Authorization, 'Basic test-only-credential');
    assert.deepEqual(JSON.parse(options.body), { ...VOICE, text: 'Hello' });
    assert.equal('language' in JSON.parse(options.body), false);
    return new Response(ndjson(audioLine('mp3-data') + '\n'));
  } }, async url => {
    const response = await post(url, 'Hello'); assert.equal(response.status, 200);
    assert.equal(response.headers.get('content-type'), 'audio/mpeg');
    assert.equal(await response.text(), 'mp3-data');
  });
});
test('missing credentials and invalid/empty/oversized text do not reach Inworld', async () => {
  const unexpected = () => { throw new Error('Unexpected upstream call'); };
  await withServer({ apiKey: '', fetchImpl: unexpected }, async url => {
    assert.equal((await post(url, 'Hello')).status, 503);
    const health = await (await fetch(url + '/health')).json();
    assert.equal(health.service, 'shruti-tts'); assert.equal(health.configured, false);
    assert.equal(health.pid, process.pid); assert.equal(health.parentPid, process.ppid);
  });
  await withServer({ apiKey: 'test-only', fetchImpl: unexpected }, async url => {
    for (const text of ['', '  ', null]) assert.equal((await post(url, text)).status, 400);
    assert.equal((await post(url, 'a'.repeat(4001))).status, 413);
  });
});
test('browser-origin requests and missing desktop headers are denied', async () => {
  await withServer({ apiKey: 'test-only' }, async url => {
    assert.equal((await post(url, 'Hello', { headers: { ...headers, Origin: 'https://example.com' } })).status, 403);
    assert.equal((await post(url, 'Hello', { headers: { 'Content-Type': 'application/json' } })).status, 403);
    assert.equal((await fetch(url + '/tts', { method: 'OPTIONS' })).status, 404);
  });
});
test('provider HTTP failures and network errors are sanitized', async () => {
  for (const upstreamStatus of [400, 401, 403, 404, 422, 429, 500, 503]) {
    await withServer({ apiKey: 'secret-test-value', fetchImpl: async () => new Response('secret-test-value', { status: upstreamStatus }) }, async url => {
      const response = await post(url, 'Hello'); assert.equal(response.status, upstreamStatus === 429 ? 429 : 502);
      assert.equal(response.headers.get('x-shruti-upstream-status'), String(upstreamStatus));
      assert.equal((await response.text()).includes('secret-test-value'), false);
    });
  }
  await withServer({ apiKey: 'test-only', fetchImpl: async () => { throw new Error('private internal detail'); } }, async url => {
    const response = await post(url, 'Hello'); assert.equal(response.status, 502);
    assert.equal(await response.text(), '{"error":"TTS_NETWORK_FAILED"}');
  });
});
test('first audio is forwarded before upstream finishes; disconnect aborts provider', async () => {
  let aborted = false, upstreamController;
  await withServer({ apiKey: 'test-only', fetchImpl: async (_url, options) => {
    options.signal.addEventListener('abort', () => { aborted = true; });
    return new Response(new ReadableStream({ start(c) { upstreamController = c; c.enqueue(Buffer.from(audioLine('first') + '\n')); }, cancel() {} }));
  } }, async url => {
    const abort = new AbortController(); const response = await post(url, 'Hello', { signal: abort.signal });
    assert.equal(Buffer.from((await response.body.getReader().read()).value).toString(), 'first');
    abort.abort();
    for (let i = 0; i < 40 && !aborted; i++) await new Promise(r => setTimeout(r, 10));
    assert.equal(aborted, true); upstreamController.close();
  });
});

test('all audio chunks and final metadata are consumed; diagnostics never contain text or credentials', async () => {
  const events = [], text = 'Private explanation with a complete ending.';
  await withServer({ apiKey: 'private-test-credential', logImpl: event => events.push(event), fetchImpl: async (_url, options) => {
    assert.equal(JSON.parse(options.body).text, text);
    return new Response(ndjson(audioLine('first-') + '\n' + audioLine('middle-') + '\n' + audioLine('ending') + '\n{"result":{"usage":{}}}', 3));
  } }, async url => {
    assert.equal(await (await post(url, text)).text(), 'first-middle-ending');
  });
  const complete = events.find(event => event.stage === 'stream_complete');
  assert.equal(complete.audioChunks, 3); assert.equal(complete.audioBytes, 19);
  assert.equal(JSON.stringify(events).includes(text), false);
  assert.equal(JSON.stringify(events).includes('private-test-credential'), false);
});

const aiInput = { model: 'gemini-3.8-flash', messages: [
  { role: 'system', content: 'Be warm and clear.' }, { role: 'user', content: 'Define an application.' },
  { role: 'assistant', content: 'An application is software for a task.' }, { role: 'user', content: 'Give an example.' },
] };
const aiPost = (url, input = aiInput, extra = {}) => fetch(url + '/ai', { method: 'POST', headers, body: JSON.stringify(input), ...extra });
const geminiResult = (finishReason = 'STOP', answer = { reply: 'A calendar app helps you plan your day.', action: 'none', query: '' }) =>
  new Response(JSON.stringify({ candidates: [{ finishReason, content: { parts: [{ thought: true, text: 'Private thought' }, { text: JSON.stringify(answer) }] } }] }));
test('Gemini uses exact model, server header key, spoken JSON and explicit complete history', async () => {
  const events = [];
  await withServer({ geminiKey: 'private-google-test', logImpl: event => events.push(event), fetchImpl: async (url, options) => {
    assert.equal(url, 'https://generativelanguage.googleapis.com/v1beta/models/gemini-3.8-flash:generateContent');
    assert.equal(options.headers['x-goog-api-key'], 'private-google-test');
    const body = JSON.parse(options.body);
    assert.equal(body.contents.length, 3); assert.equal(body.contents[1].role, 'model');
    assert.equal(body.contents[1].parts[0].text, aiInput.messages[2].content);
    assert.equal(body.generationConfig.thinkingConfig.thinkingLevel, 'low');
    assert.equal(body.generationConfig.responseFormat.text.mimeType, 'APPLICATION_JSON');
    return geminiResult();
  } }, async url => {
    const response = await aiPost(url); assert.equal(response.status, 200); const value = await response.json();
    assert.equal(value.model, 'gemini-3.8-flash'); assert.equal(value.reply, 'A calendar app helps you plan your day.');
    assert.equal(JSON.stringify(value).includes('Private thought'), false);
  });
  assert.equal(JSON.stringify(events).includes('private-google-test'), false);
  assert.equal(JSON.stringify(events).includes(aiInput.messages[2].content), false);
});
test('Gemini missing key, invalid requests and browser origins never generate or fall back', async () => {
  const unexpected = async () => { throw new Error('Unexpected provider request'); };
  await withServer({ geminiKey: '', fetchImpl: unexpected }, async url => {
    assert.equal((await aiPost(url)).status, 503);
    assert.equal((await (await aiPost(url)).json()).error, 'GEMINI_NOT_CONFIGURED');
  });
  await withServer({ geminiKey: 'test-only', fetchImpl: unexpected }, async url => {
    assert.equal((await aiPost(url, { ...aiInput, model: '../../other-endpoint' })).status, 400);
    assert.equal((await aiPost(url, aiInput, { headers: { ...headers, Origin: 'https://evil.example' } })).status, 403);
  });
});
test('Gemini permanent errors and incomplete/blocked responses are sanitized and never retried', async () => {
  for (const [status, code] of [[400, 'GEMINI_REQUEST_REJECTED'], [401, 'GEMINI_AUTH_FAILED'], [403, 'GEMINI_AUTH_FAILED'], [404, 'GEMINI_MODEL_UNAVAILABLE'], [501, 'GEMINI_FAILED']]) {
    let calls = 0;
    await withServer({ geminiKey: 'test-only', fetchImpl: async () => { calls++; return new Response('private-body', { status }); } }, async url => {
      const response = await aiPost(url); assert.equal((await response.json()).error, code); assert.equal(calls, 1);
    });
  }
  for (const [finish, code] of [['MAX_TOKENS', 'GEMINI_INCOMPLETE'], ['SAFETY', 'GEMINI_BLOCKED']])
    await withServer({ geminiKey: 'test-only', fetchImpl: async () => geminiResult(finish) }, async url => assert.equal((await (await aiPost(url)).json()).error, code));
  await withServer({ geminiKey: 'test-only', retryWaitImpl: async () => {}, fetchImpl: async () => { throw new Error('private-network-detail'); } }, async url =>
    assert.equal((await (await aiPost(url)).json()).error, 'GEMINI_NETWORK_FAILED'));
});

test('Gemini transient statuses use at most four attempts and exponential jittered waits', async () => {
  for (const status of [408, 429, 500, 502, 503, 504]) {
    let calls = 0; const delays = [];
    await withServer({ geminiKey: 'test-only', retryRandomImpl: () => 0.5, retryWaitImpl: async ms => { delays.push(ms); },
      fetchImpl: async () => { calls++; return new Response(JSON.stringify({ error: { code: status, status: 'UNAVAILABLE', message: 'Please try again later.' } }), { status }); } }, async url => {
      const response = await aiPost(url); assert.equal(response.headers.get('x-shruti-gemini-status'), String(status));
      assert.equal((await response.json()).error, status === 429 ? 'GEMINI_RATE_LIMIT' : 'GEMINI_UNAVAILABLE');
    });
    assert.equal(calls, 4); assert.deepEqual(delays, [1125, 2125, 4125]);
  }
});

test('Gemini retries recover once, retain body privacy and honor server retry timing', async () => {
  let calls = 0; const events = [], delays = [];
  await withServer({ geminiKey: 'test-secret-key', logImpl: e => events.push(e), retryWaitImpl: async ms => { delays.push(ms); }, retryRandomImpl: () => 0,
    fetchImpl: async () => ++calls === 1 ? new Response(JSON.stringify({ error: { code: 503, status: 'UNAVAILABLE', message: 'Temporarily unavailable. test-secret-key ' + aiInput.messages[2].content,
      details: [{ '@type': 'type.googleapis.com/google.rpc.RetryInfo', retryDelay: '3s' }, { '@type': 'type.googleapis.com/google.rpc.ErrorInfo', reason: 'MODEL_OVERLOADED', metadata: { key: 'test-secret-key' } }] } }), { status: 503, headers: { 'Retry-After': '2' } }) : geminiResult() }, async url => {
      assert.equal((await aiPost(url)).status, 200);
    });
  assert.equal(calls, 2); assert.deepEqual(delays, [3000]);
  const recorded = JSON.stringify(events); assert.equal(recorded.includes('test-secret-key'), false); assert.equal(recorded.includes(aiInput.messages[2].content), false);
  assert.equal(events.find(e => e.stage === 'gemini_provider_error').body.error.status, 'UNAVAILABLE');
  assert.equal(recorded.includes('MODEL_OVERLOADED'), true);
});

test('Gemini respects daily quota and Retry-After beyond the overall deadline', async () => {
  for (const [status, message, retryAfter] of [[429, 'Daily quota exceeded', ''], [503, 'Overloaded', '120']]) {
    let calls = 0;
    await withServer({ geminiKey: 'test-only', timeoutMs: 1000, retryWaitImpl: async () => { throw new Error('Must not wait'); },
      fetchImpl: async () => { calls++; return new Response(JSON.stringify({ error: { status: 'RESOURCE_EXHAUSTED', message } }), { status, headers: { 'Retry-After': retryAfter } }); } }, async url => assert.notEqual((await aiPost(url)).status, 200));
    assert.equal(calls, 1);
  }
});

test('Gemini non-JSON errors stay private and retain the final HTTP classification', async () => {
  let calls = 0; const events = [];
  await withServer({ geminiKey: 'test-only', logImpl: e => events.push(e), retryWaitImpl: async () => {},
    fetchImpl: async () => { calls++; return new Response('<html>private-body test-only</html>', { status: 429 }); } }, async url =>
      assert.equal((await (await aiPost(url)).json()).error, 'GEMINI_RATE_LIMIT'));
  assert.equal(calls, 4); assert.equal(JSON.stringify(events).includes('private-body'), false);
});

test('Gemini overall deadline also bounds retry sleeps', async () => {
  let calls = 0;
  await withServer({ geminiKey: 'test-only', timeoutMs: 30,
    retryWaitImpl: async (_ms, _value, options) => new Promise((_resolve, reject) => options.signal.addEventListener('abort', () => reject(new Error('Deadline')))),
    retryRandomImpl: () => 0, fetchImpl: async () => { calls++; return new Response('{}', { status: 503 }); } }, async url => {
      // The one-second delay cannot fit the budget, so do not begin it.
      assert.equal((await (await aiPost(url)).json()).error, 'GEMINI_UNAVAILABLE');
    });
  assert.equal(calls, 1);
});

test('Gemini attempt timeouts/network failures are bounded and can recover', async () => {
  let calls = 0;
  await withServer({ geminiKey: 'test-only', geminiAttemptTimeoutMs: 15, retryWaitImpl: async () => {},
    fetchImpl: async (_url, options) => {
      calls++; if (calls === 1) return new Promise((_resolve, reject) => options.signal.addEventListener('abort', () => reject(new Error('Timeout'))));
      if (calls === 2) throw new Error('Private network error'); return geminiResult();
    } }, async url => assert.equal((await aiPost(url)).status, 200));
  assert.equal(calls, 3);
});

test('Gemini cancellation interrupts real retry sleep without another attempt', async () => {
  let calls = 0; const events = [];
  await withServer({ geminiKey: 'test-only', logImpl: e => events.push(e), fetchImpl: async () => { calls++; return new Response('{}', { status: 503 }); } }, async url => {
    const stop = new AbortController(); const pending = aiPost(url, aiInput, { signal: stop.signal }).catch(() => {});
    for (let i = 0; i < 50 && !events.some(e => e.stage === 'gemini_retry'); i++) await new Promise(resolve => setTimeout(resolve, 10));
    assert.equal(events.some(e => e.stage === 'gemini_retry'), true); stop.abort(); await pending;
    for (let i = 0; i < 50 && !events.some(e => e.code === 'GEMINI_CANCELLED'); i++) await new Promise(resolve => setTimeout(resolve, 10));
    assert.equal(events.some(e => e.code === 'GEMINI_CANCELLED'), true); assert.equal(calls, 1);
  });
});
test('Gemini timeout/disconnect cancel provider; arbitrary actions and oversized replies are rejected', async () => {
  await withServer({ geminiKey: 'test-only', timeoutMs: 30, fetchImpl: async (_url, options) => new Promise((_resolve, reject) =>
    options.signal.addEventListener('abort', () => reject(new Error('private-timeout')))) }, async url =>
    assert.equal((await (await aiPost(url)).json()).error, 'GEMINI_TIMED_OUT'));
  for (const answer of [{ reply: 'Hello', action: 'run_shell', query: 'powershell' }, { reply: 'x'.repeat(4001), action: 'none', query: '' }])
    await withServer({ geminiKey: 'test-only', fetchImpl: async () => geminiResult('STOP', answer) }, async url =>
      assert.equal((await (await aiPost(url)).json()).error, 'GEMINI_INVALID_RESPONSE'));
});

test('TTS timeout allows ongoing slow playback/streaming for a complete spoken reply', async () => {
  await withServer({ apiKey: 'test-only', timeoutMs: 30, fetchImpl: async () => new Response(new ReadableStream({ start(c) {
    c.enqueue(Buffer.from(audioLine('first') + '\n'));
    setTimeout(() => { c.enqueue(Buffer.from(audioLine('last') + '\n')); c.close(); }, 70);
  } })) }, async url => assert.equal(await (await post(url, 'Hello')).text(), 'firstlast'));
});

test('cancelling the desktop AI request aborts Gemini and records cancellation separately from timeout', async () => {
  let started = false, aborted = false; const events = [];
  await withServer({ geminiKey: 'test-only', logImpl: event => events.push(event), fetchImpl: async (_url, options) => {
    started = true;
    return new Promise((_resolve, reject) => options.signal.addEventListener('abort', () => { aborted = true; reject(new Error('private-cancel-detail')); }));
  } }, async url => {
    const stop = new AbortController(); const pending = aiPost(url, aiInput, { signal: stop.signal }).catch(() => {});
    for (let i = 0; i < 30 && !started; i++) await new Promise(resolve => setTimeout(resolve, 10));
    assert.equal(started, true); stop.abort(); await pending;
    for (let i = 0; i < 30 && !aborted; i++) await new Promise(resolve => setTimeout(resolve, 10));
    assert.equal(aborted, true);
  });
  assert.equal(events.some(event => event.code === 'GEMINI_CANCELLED'), true);
});
