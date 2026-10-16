import { randomUUID } from 'node:crypto';
import { setTimeout as retryWait } from 'node:timers/promises';

// This explicit free route is reviewed alongside OPENROUTER.md. Never substitute a
// different model/provider automatically: privacy terms and price may differ.
export const OPENROUTER_MODEL = 'dots-studio/dots-3-note-preview:free';
export const OPENROUTER_PROVIDER = 'atlas-cloud/fp8';
const CANONICAL_MODEL = 'dots-studio/dots-3-note-preview-20260813';
const SERVED_MODELS = [OPENROUTER_MODEL, CANONICAL_MODEL, CANONICAL_MODEL + ':free'];
const ENDPOINT = 'https://openrouter.ai/api/v1/chat/completions';
const ACTIONS = ['none', 'open_notepad', 'open_calculator', 'open_browser', 'open_youtube', 'open_chatgpt', 'search', 'time', 'date', 'datetime', 'help'];
const SCHEMA = {
  type: 'object', properties: {
    reply: { type: 'string', description: 'The complete answer to speak aloud in English.' },
    action: { type: 'string', enum: ACTIONS }, query: { type: 'string' },
  }, required: ['reply', 'action', 'query'], additionalProperties: false,
};
class OpenRouterError extends Error {
  constructor(status, code) { super(code); this.status = status; this.code = code; }
}
function fail(response, status, code) {
  if (response.destroyed) return;
  if (response.headersSent) { response.destroy(); return; }
  response.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
  response.end(JSON.stringify({ error: code }));
}
async function readInput(request) {
  const chunks = []; let size = 0;
  for await (const chunk of request) {
    size += chunk.length;
    if (size > 300000) throw new OpenRouterError(413, 'AI_INPUT_LIMIT');
    chunks.push(chunk);
  }
  let input;
  try { input = JSON.parse(Buffer.concat(chunks).toString('utf8')); }
  catch { throw new OpenRouterError(400, 'AI_INVALID_REQUEST'); }
  if (input?.model !== OPENROUTER_MODEL || input?.provider !== OPENROUTER_PROVIDER)
    throw new OpenRouterError(400, 'OPENROUTER_MODEL_UNAVAILABLE');
  if (!Array.isArray(input.messages) || input.messages.length < 2 || input.messages.length > 202 ||
      input.messages[0]?.role !== 'system' || input.messages.at(-1)?.role !== 'user')
    throw new OpenRouterError(400, 'AI_INVALID_REQUEST');
  let characters = 0;
  const messages = input.messages.map((message, index) => {
    if (!['system', 'user', 'assistant'].includes(message?.role) ||
        (index > 0 && message.role === 'system') || typeof message.content !== 'string' ||
        !message.content.trim() || message.content.length > 20000)
      throw new OpenRouterError(400, 'AI_INVALID_REQUEST');
    characters += message.content.length;
    // Only the supported fields can cross the trust boundary. Ignore extra input
    // properties such as user-supplied tools, routing overrides or credentials.
    return { role: message.role, content: message.content };
  });
  if (characters > 68000) throw new OpenRouterError(413, 'AI_INPUT_LIMIT');
  return { messages, characters };
}
async function boundedText(response, limit, signal) {
  if (!response.body) return '';
  const reader = response.body.getReader(); const chunks = []; let size = 0;
  const abortRead = () => { void reader.cancel().catch(() => {}); };
  signal.addEventListener('abort', abortRead, { once: true });
  try {
    signal.throwIfAborted();
    while (true) {
      const { done, value } = await reader.read(); signal.throwIfAborted();
      if (done) break;
      size += value.length;
      if (size > limit) throw new OpenRouterError(502, 'OPENROUTER_INVALID_RESPONSE');
      chunks.push(Buffer.from(value));
    }
    return Buffer.concat(chunks).toString('utf8');
  } finally {
    signal.removeEventListener('abort', abortRead);
    await reader.cancel().catch(() => {}); reader.releaseLock();
  }
}
function httpError(status, raw = '') {
  // Inspect known error categories locally, but never log/return provider messages
  // or metadata: they can include a key, prompt, upstream body or account details.
  let message = '';
  try { message = JSON.parse(raw)?.error?.message ?? ''; } catch { }
  const privacyUnavailable = status === 404 && typeof message === 'string' && /privacy|data policy|data collection|zdr/i.test(message);
  const code = status === 401 || status === 403 ? 'OPENROUTER_AUTH_FAILED' :
    status === 402 ? 'OPENROUTER_PAYMENT_REQUIRED' : privacyUnavailable ? 'OPENROUTER_PRIVACY_UNAVAILABLE' :
    status === 404 ? 'OPENROUTER_MODEL_UNAVAILABLE' : status === 429 ? 'OPENROUTER_RATE_LIMIT' :
    [408, 500, 502, 503, 504].includes(status) ? 'OPENROUTER_UNAVAILABLE' :
    [400, 422].includes(status) ? 'OPENROUTER_REQUEST_REJECTED' : 'OPENROUTER_FAILED';
  return new OpenRouterError(status === 429 ? 429 : 502, code);
}
function retryAfter(response) {
  const value = response.headers.get('retry-after');
  const delay = value == null ? 0 : /^\d+(?:\.\d+)?$/.test(value) ? Number(value) * 1000 : Date.parse(value) - Date.now();
  return Number.isFinite(delay) ? Math.max(0, delay) : 0;
}
function validTokens(value) { return Number.isSafeInteger(value) && value >= 0 ? value : 0; }

export async function serveOpenRouter(request, response, {
  openRouterKey, fetchImpl = fetch, logImpl = () => {}, controllers = new Set(), timeoutMs = 90000,
  openRouterAttemptTimeoutMs = 30000, retryWaitImpl = retryWait, retryRandomImpl = Math.random,
}) {
  if (!openRouterKey?.trim()) return fail(response, 503, 'OPENROUTER_NOT_CONFIGURED');
  const controller = new AbortController(); controllers.add(controller);
  let timedOut = false;
  const started = Date.now(), requestId = randomUUID();
  const timer = setTimeout(() => { timedOut = true; controller.abort(); }, timeoutMs);
  const disconnected = () => { if (!response.writableEnded) controller.abort(); };
  response.on('close', disconnected);
  const metadata = { requestId, model: OPENROUTER_MODEL, provider: OPENROUTER_PROVIDER };
  try {
    const { messages, characters } = await readInput(request);
    controller.signal.throwIfAborted();
    logImpl({ stage: 'openrouter_request', ...metadata, historyMessages: messages.length - 2, inputCharacters: characters });
    const body = JSON.stringify({
      model: OPENROUTER_MODEL, messages, stream: false, max_tokens: 4096,
      response_format: { type: 'json_schema', json_schema: { name: 'shruti_reply', strict: true, schema: SCHEMA } },
      provider: {
        only: [OPENROUTER_PROVIDER], order: [OPENROUTER_PROVIDER], allow_fallbacks: false,
        require_parameters: true, data_collection: 'deny', max_price: { prompt: 0, completion: 0 },
      },
    });
    let raw;
    for (let attempt = 1; attempt <= 4; attempt++) {
      controller.signal.throwIfAborted();
      const attemptController = new AbortController(); let attemptTimedOut = false;
      const abortAttempt = () => attemptController.abort();
      controller.signal.addEventListener('abort', abortAttempt, { once: true });
      const attemptTimer = setTimeout(() => { attemptTimedOut = true; attemptController.abort(); }, openRouterAttemptTimeoutMs);
      let failure, retry = false, requestedDelay = 0;
      try {
        const upstream = await fetchImpl(ENDPOINT, {
          method: 'POST', headers: { Authorization: 'Bearer ' + openRouterKey.trim(), 'Content-Type': 'application/json', 'X-OpenRouter-Title': 'Shruti' },
          body, signal: attemptController.signal,
        });
        logImpl({ stage: 'openrouter_http', ...metadata, attempt, status: upstream.status });
        response.setHeader('X-Shruti-OpenRouter-Status', String(upstream.status));
        const errorBody = await boundedText(upstream, upstream.ok ? 1000000 : 65536, attemptController.signal);
        let errorStatus = upstream.status;
        if (upstream.ok) {
          let envelope; try { envelope = JSON.parse(errorBody); } catch { throw new OpenRouterError(502, 'OPENROUTER_INVALID_RESPONSE'); }
          if (!envelope?.error) { raw = errorBody; break; }
          // A provider can fail after OpenRouter has already sent HTTP 200 headers.
          // Classify that envelope before leaving the bounded retry loop.
          errorStatus = Number.isInteger(envelope.error.code) && envelope.error.code >= 400 && envelope.error.code <= 599 ? envelope.error.code : 502;
          response.setHeader('X-Shruti-OpenRouter-Status', String(errorStatus));
        }
        failure = httpError(errorStatus, errorBody);
        logImpl({ stage: 'openrouter_provider_error', ...metadata, attempt, httpStatus: upstream.status, errorStatus, code: failure.code });
        retry = [408, 429, 500, 502, 503, 504].includes(errorStatus);
        // Daily exhaustion does not recover during this short retry window.
        if (errorStatus === 429 && /daily|per[ _-]?day|daily_limit/i.test(errorBody)) retry = false;
        requestedDelay = retryAfter(upstream);
      } catch (error) {
        controller.signal.throwIfAborted();
        if (error instanceof OpenRouterError) throw error;
        failure = new OpenRouterError(502, attemptTimedOut ? 'OPENROUTER_TIMED_OUT' : 'OPENROUTER_NETWORK_FAILED');
        retry = true;
        logImpl({ stage: 'openrouter_attempt_failed', ...metadata, attempt, code: failure.code });
      } finally { clearTimeout(attemptTimer); controller.signal.removeEventListener('abort', abortAttempt); }
      if (!retry || attempt === 4) throw failure;
      const delayMs = Math.max(1000 * 2 ** (attempt - 1) + Math.floor(Math.min(1, Math.max(0, retryRandomImpl())) * 250), requestedDelay);
      if (Date.now() - started + delayMs >= timeoutMs) throw failure;
      logImpl({ stage: 'openrouter_retry', ...metadata, attempt, nextAttempt: attempt + 1, delayMs, code: failure.code });
      await retryWaitImpl(delayMs, undefined, { signal: controller.signal });
    }
    controller.signal.throwIfAborted();
    let data; try { data = JSON.parse(raw); } catch { throw new OpenRouterError(502, 'OPENROUTER_INVALID_RESPONSE'); }
    if (data?.error) throw httpError(Number.isInteger(data.error.code) ? data.error.code : 502, raw);
    if (!SERVED_MODELS.includes(data?.model)) throw new OpenRouterError(502, 'OPENROUTER_INVALID_RESPONSE');
    if (data.provider != null && !['AtlasCloud', 'Atlas Cloud', 'atlas-cloud', OPENROUTER_PROVIDER].includes(data.provider))
      throw new OpenRouterError(502, 'OPENROUTER_INVALID_RESPONSE');
    const choice = data.choices?.[0];
    if (choice?.finish_reason === 'content_filter' || choice?.message?.refusal) throw new OpenRouterError(502, 'OPENROUTER_BLOCKED');
    if (!choice || choice.finish_reason !== 'stop') throw new OpenRouterError(502, 'OPENROUTER_INCOMPLETE');
    let answer;
    try { answer = JSON.parse(choice.message.content); } catch { throw new OpenRouterError(502, 'OPENROUTER_INVALID_RESPONSE'); }
    if (!answer || Object.keys(answer).sort().join(',') !== 'action,query,reply' || typeof answer.reply !== 'string' ||
        !answer.reply.trim() || answer.reply.length > 4000 || !ACTIONS.includes(answer.action) ||
        typeof answer.query !== 'string' || answer.query.length > 1000 || /[\x00-\x1f]/.test(answer.query))
      throw new OpenRouterError(502, 'OPENROUTER_INVALID_RESPONSE');
    logImpl({ stage: 'openrouter_completed', ...metadata, servedModel: data.model, providerIdentityReported: data.provider != null, finishReason: 'STOP', answerCharacters: answer.reply.length,
      action: answer.action, elapsedMs: Date.now() - started, inputTokens: validTokens(data.usage?.prompt_tokens), outputTokens: validTokens(data.usage?.completion_tokens) });
    response.writeHead(200, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
    response.end(JSON.stringify({ reply: answer.reply.trim(), action: answer.action, query: answer.query,
      model: OPENROUTER_MODEL, provider: OPENROUTER_PROVIDER, finishReason: 'STOP' }));
  } catch (error) {
    const code = error instanceof OpenRouterError ? error.code : controller.signal.aborted ?
      timedOut ? 'OPENROUTER_TIMED_OUT' : 'OPENROUTER_CANCELLED' : 'OPENROUTER_NETWORK_FAILED';
    logImpl({ stage: 'openrouter_failed', ...metadata, code, elapsedMs: Date.now() - started });
    fail(response, error instanceof OpenRouterError ? error.status : 502, code);
  } finally { clearTimeout(timer); response.off('close', disconnected); controllers.delete(controller); }
}
