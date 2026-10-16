import test from 'node:test';
import assert from 'node:assert/strict';
import { once } from 'node:events';
import { createTtsServer } from './server.mjs';
import { OPENROUTER_MODEL, OPENROUTER_PROVIDER } from './openrouter.mjs';

const headers = { 'Content-Type': 'application/json', 'X-Shruti-Client': 'winforms-v1' };
const input = { model: OPENROUTER_MODEL, provider: OPENROUTER_PROVIDER, messages: [
  { role: 'system', content: 'Give warm and accurate complete spoken answers.' },
  { role: 'user', content: 'What is an application?' },
  { role: 'assistant', content: 'An application is a program that helps someone do a task.' },
  { role: 'user', content: 'Give an example of that.' },
] };
const answer = { reply: 'A calendar application helps you plan appointments.', action: 'none', query: '' };
function result(overrides = {}, responseAnswer = answer) {
  return new Response(JSON.stringify({ model: OPENROUTER_MODEL, provider: 'AtlasCloud',
    choices: [{ finish_reason: 'stop', message: { role: 'assistant', content: JSON.stringify(responseAnswer), reasoning: 'Private thought' } }],
    usage: { prompt_tokens: 90, completion_tokens: 45 }, ...overrides }));
}
async function withServer(options, run) {
  const server = createTtsServer({ openRouterKey: 'unit-test-private-key', logImpl: () => {}, retryWaitImpl: async () => {}, retryRandomImpl: () => 0, ...options });
  server.listen(0, '127.0.0.1'); await once(server, 'listening');
  try { await run('http://127.0.0.1:' + server.address().port); }
  finally { server.closeAllConnections(); await new Promise(resolve => server.close(resolve)); }
}
const post = (url, body = input, extra = {}) => fetch(url + '/ai/openrouter', { method: 'POST', headers, body: JSON.stringify(body), ...extra });
async function until(predicate) {
  for (let i = 0; i < 100 && !predicate(); i++) await new Promise(resolve => setTimeout(resolve, 10));
  assert.ok(predicate());
}

test('OpenRouter pins current free model/provider and forwards full history with server-only authorization', async () => {
  const events = [];
  await withServer({ logImpl: event => events.push(event), fetchImpl: async (url, options) => {
    assert.equal(url, 'https://openrouter.ai/api/v1/chat/completions');
    assert.equal(options.headers.Authorization, 'Bearer unit-test-private-key');
    const body = JSON.parse(options.body);
    assert.equal(body.model, OPENROUTER_MODEL); assert.deepEqual(body.messages, input.messages);
    assert.equal(body.stream, false); assert.equal(body.max_tokens, 4096);
    assert.deepEqual(body.provider, { only: [OPENROUTER_PROVIDER], order: [OPENROUTER_PROVIDER], allow_fallbacks: false,
      require_parameters: true, data_collection: 'deny', max_price: { prompt: 0, completion: 0 } });
    assert.equal('models' in body, false); assert.equal('zdr' in body.provider, false);
    assert.equal(body.response_format.type, 'json_schema'); assert.equal(body.response_format.json_schema.strict, true);
    assert.deepEqual(body.response_format.json_schema.schema.required, ['reply', 'action', 'query']);
    return result();
  } }, async url => {
    const response = await post(url); assert.equal(response.status, 200);
    assert.equal(response.headers.get('X-Shruti-OpenRouter-Status'), '200');
    assert.deepEqual(await response.json(), { ...answer, model: OPENROUTER_MODEL, provider: OPENROUTER_PROVIDER, finishReason: 'STOP' });
    const health = await (await fetch(url + '/health')).json();
    assert.equal(health.openRouterConfigured, true); assert.equal(health.openRouterProtocol, 1);
  });
  const complete = events.find(event => event.stage === 'openrouter_completed');
  assert.equal(complete.providerIdentityReported, true); assert.equal(complete.outputTokens, 45);
  const serialized = JSON.stringify(events);
  for (const secret of ['unit-test-private-key', 'Private thought', answer.reply, ...input.messages.map(message => message.content)])
    assert.equal(serialized.includes(secret), false);
});

test('OpenRouter missing key, model/provider changes and invalid histories never contact a provider', async () => {
  const fetchImpl = async () => assert.fail('Unexpected outbound call');
  await withServer({ openRouterKey: '', fetchImpl }, async url => {
    assert.deepEqual(await (await post(url)).json(), { error: 'OPENROUTER_NOT_CONFIGURED' });
    assert.equal((await (await fetch(url + '/health')).json()).openRouterConfigured, false);
  });
  await withServer({ fetchImpl }, async url => {
    for (const invalid of [
      { ...input, model: 'paid/other-model' }, { ...input, provider: 'another-provider' },
      { ...input, messages: [] }, { ...input, messages: [{ role: 'system', content: 'Hi' }, { role: 'user', content: '' }] },
      { ...input, messages: [{ role: 'system', content: 'Hi' }, { role: 'system', content: 'Again' }, input.messages[1]] },
      { ...input, messages: [input.messages[0], { role: 'user', content: 'a'.repeat(20001) }] },
    ]) assert.equal((await post(url, invalid)).status, 400);
  });
});

test('OpenRouter browser requests and missing desktop header are rejected', async () => {
  await withServer({ fetchImpl: async () => assert.fail('Unexpected outbound call') }, async url => {
    assert.equal((await post(url, input, { headers: { ...headers, Origin: 'https://example.test' } })).status, 403);
    assert.equal((await post(url, input, { headers: { 'Content-Type': 'application/json' } })).status, 403);
    assert.equal((await fetch(url + '/ai/openrouter', { method: 'OPTIONS' })).status, 404);
  });
});

test('OpenRouter permanent HTTP errors never retry or reveal upstream messages', async () => {
  const codes = { 400: 'REQUEST_REJECTED', 401: 'AUTH_FAILED', 402: 'PAYMENT_REQUIRED', 403: 'AUTH_FAILED', 404: 'MODEL_UNAVAILABLE', 422: 'REQUEST_REJECTED' };
  for (const [httpStatus, suffix] of Object.entries(codes)) {
    let calls = 0; const events = [];
    await withServer({ logImpl: event => events.push(event), fetchImpl: async () => {
      calls++; return new Response(JSON.stringify({ error: { code: Number(httpStatus), message: 'unit-test-private-key ' + input.messages[3].content } }), { status: Number(httpStatus) });
    } }, async url => {
      const response = await post(url); assert.equal(response.status, 502);
      assert.equal(response.headers.get('X-Shruti-OpenRouter-Status'), httpStatus);
      assert.deepEqual(await response.json(), { error: 'OPENROUTER_' + suffix });
    });
    assert.equal(calls, 1);
    assert.equal(JSON.stringify(events).includes('unit-test-private-key'), false);
    assert.equal(JSON.stringify(events).includes(input.messages[3].content), false);
  }
});

test('OpenRouter explains unavailable privacy routes without loosening routing', async () => {
  let calls = 0;
  await withServer({ fetchImpl: async () => { calls++; return new Response(JSON.stringify({ error: { message: 'No endpoints found that match your data policy.' } }), { status: 404 }); } }, async url => {
    assert.deepEqual(await (await post(url)).json(), { error: 'OPENROUTER_PRIVACY_UNAVAILABLE' });
  });
  assert.equal(calls, 1);
});

test('OpenRouter transient status retries are bounded with exponential backoff and jitter', async () => {
  for (const status of [408, 429, 500, 502, 503, 504]) {
    let calls = 0; const waits = [];
    await withServer({ retryRandomImpl: () => 0.5, retryWaitImpl: async delay => { waits.push(delay); },
      fetchImpl: async () => { calls++; return new Response('{}', { status }); } }, async url => {
      const response = await post(url); assert.equal(response.status, status === 429 ? 429 : 502);
      assert.deepEqual(await response.json(), { error: status === 429 ? 'OPENROUTER_RATE_LIMIT' : 'OPENROUTER_UNAVAILABLE' });
    });
    assert.equal(calls, 4); assert.deepEqual(waits, [1125, 2125, 4125]);
  }
});

test('OpenRouter retries temporary errors embedded in HTTP 200 without leaking provider details', async () => {
  let calls = 0; const events = [];
  await withServer({ logImpl: e => events.push(e), fetchImpl: async () => ++calls === 1 ?
    new Response(JSON.stringify({ error: { code: 503, message: 'unit-test-private-key ' + input.messages[3].content } })) : result()
  }, async url => assert.equal((await post(url)).status, 200));
  assert.equal(calls, 2);
  const error = events.find(e => e.stage === 'openrouter_provider_error');
  assert.equal(error.httpStatus, 200); assert.equal(error.errorStatus, 503);
  assert.equal(JSON.stringify(events).includes('unit-test-private-key'), false);
  assert.equal(JSON.stringify(events).includes(input.messages[3].content), false);
});

test('OpenRouter embedded service errors stay bounded and permanent embedded errors do not retry', async () => {
  for (const [status, expectedCalls, code] of [[503, 4, 'OPENROUTER_UNAVAILABLE'], [401, 1, 'OPENROUTER_AUTH_FAILED'], [402, 1, 'OPENROUTER_PAYMENT_REQUIRED']]) {
    let calls = 0;
    await withServer({ fetchImpl: async () => { calls++; return new Response(JSON.stringify({ error: { code: status, message: 'Private provider error' } })); } }, async url => {
      const response = await post(url); assert.equal(response.headers.get('X-Shruti-OpenRouter-Status'), String(status));
      assert.equal((await response.json()).error, code);
    });
    assert.equal(calls, expectedCalls);
  }
});

test('OpenRouter retry succeeds on same approved route; Retry-After and daily quota are respected', async () => {
  let calls = 0; const waits = [];
  await withServer({ retryWaitImpl: async delay => { waits.push(delay); }, fetchImpl: async (_url, options) => {
    assert.deepEqual(JSON.parse(options.body).provider.only, [OPENROUTER_PROVIDER]);
    return ++calls < 3 ? new Response('{}', { status: 503, headers: { 'Retry-After': '3' } }) : result();
  } }, async url => assert.equal((await post(url)).status, 200));
  assert.equal(calls, 3); assert.deepEqual(waits, [3000, 3000]);
  for (const responseFactory of [
    () => new Response('{}', { status: 429, headers: { 'Retry-After': '120' } }),
    () => new Response('{"error":{"message":"Daily free model quota exhausted."}}', { status: 429 }),
  ]) {
    calls = 0;
    await withServer({ retryWaitImpl: async () => assert.fail('Must not wait'), fetchImpl: async () => { calls++; return responseFactory(); } }, async url => {
      assert.deepEqual(await (await post(url)).json(), { error: 'OPENROUTER_RATE_LIMIT' });
    });
    assert.equal(calls, 1);
  }
});

test('OpenRouter refuses incomplete, empty, malformed and different-model/provider responses', async () => {
  const cases = [
    [() => result({ choices: [{ finish_reason: 'length', message: { content: JSON.stringify(answer) } }] }), 'INCOMPLETE'],
    [() => result({ choices: [{ finish_reason: 'content_filter', message: {} }] }), 'BLOCKED'],
    [() => result({}, { ...answer, reply: '  ' }), 'INVALID_RESPONSE'],
    [() => result({}, { ...answer, action: 'run_shell' }), 'INVALID_RESPONSE'],
    [() => result({}, { ...answer, extra: 'Unexpected tool' }), 'INVALID_RESPONSE'],
    [() => result({ choices: [{ finish_reason: 'stop', message: { content: '{bad}' } }] }), 'INVALID_RESPONSE'],
    [() => result({ model: 'another-model' }), 'INVALID_RESPONSE'],
    [() => result({ provider: 'Another Provider' }), 'INVALID_RESPONSE'],
  ];
  for (const [fetchImpl, suffix] of cases) await withServer({ fetchImpl }, async url => {
    assert.deepEqual(await (await post(url)).json(), { error: 'OPENROUTER_' + suffix });
  });
});

test('OpenRouter accepts only catalog-verified canonical aliases and records the served identity', async () => {
  for (const model of ['dots-studio/dots-3-note-preview-20260813', 'dots-studio/dots-3-note-preview-20260813:free']) {
    const events = [];
    await withServer({ logImpl: event => events.push(event), fetchImpl: async () => result({ model }) }, async url => {
      const body = await (await post(url)).json(); assert.equal(body.model, OPENROUTER_MODEL);
    });
    assert.equal(events.find(event => event.stage === 'openrouter_completed').servedModel, model);
  }
});

test('OpenRouter total timeout aborts upstream and returns a safe error', async () => {
  let aborted = false;
  await withServer({ timeoutMs: 40, fetchImpl: async (_url, { signal }) => new Promise((resolve, reject) => {
    signal.addEventListener('abort', () => { aborted = true; reject(signal.reason); }, { once: true });
  }) }, async url => {
    assert.deepEqual(await (await post(url)).json(), { error: 'OPENROUTER_TIMED_OUT' });
  });
  assert.equal(aborted, true);
});

test('OpenRouter interruption cancels a retry delay without any extra generation', async () => {
  let calls = 0, waiting = false; const events = [];
  await withServer({ logImpl: event => events.push(event), fetchImpl: async () => { calls++; return new Response('{}', { status: 503 }); },
    retryWaitImpl: async (_delay, _unused, { signal }) => new Promise((resolve, reject) => {
      waiting = true; signal.addEventListener('abort', () => reject(signal.reason), { once: true });
    }),
  }, async url => {
    const abort = new AbortController(); const pending = post(url, input, { signal: abort.signal });
    await until(() => waiting); abort.abort(); await assert.rejects(pending);
    await until(() => events.some(event => event.code === 'OPENROUTER_CANCELLED'));
  });
  assert.equal(calls, 1);
});

test('OpenRouter interrupted upstream body is cancelled and never returns a partial answer', async () => {
  let reading = false, cancelled = false; const events = [];
  await withServer({ logImpl: event => events.push(event), fetchImpl: async () => new Response(new ReadableStream({
    start(controller) { controller.enqueue(Buffer.from('{"model":')); reading = true; },
    cancel() { cancelled = true; },
  })) }, async url => {
    const abort = new AbortController(); const pending = post(url, input, { signal: abort.signal });
    await until(() => reading); abort.abort(); await assert.rejects(pending);
    await until(() => cancelled && events.some(event => event.code === 'OPENROUTER_CANCELLED'));
  });
});

test('OpenRouter network failures are retried but never expose exception details', async () => {
  const events = []; let calls = 0;
  await withServer({ logImpl: event => events.push(event), fetchImpl: async () => { calls++; throw new Error('unit-test-private-key private network detail'); } }, async url => {
    assert.deepEqual(await (await post(url)).json(), { error: 'OPENROUTER_NETWORK_FAILED' });
  });
  assert.equal(calls, 4); assert.equal(JSON.stringify(events).includes('private network detail'), false);
});
