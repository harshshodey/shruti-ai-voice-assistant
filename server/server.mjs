import http from 'node:http';
import { pathToFileURL } from 'node:url';
import { once } from 'node:events';
import fs from 'node:fs';
import path from 'node:path';
import { randomUUID, timingSafeEqual } from 'node:crypto';
import { setTimeout as retryWait } from 'node:timers/promises';
import { serveOpenRouter } from './openrouter.mjs';
import { heartAudio } from './heart.mjs';

function safeLog(event) {
  // Only stage metadata, IDs, codes and explicitly sanitized provider errors are passed here.
  if (!process.env.LOCALAPPDATA) return;
  try {
    const directory = path.join(process.env.LOCALAPPDATA, 'Shruti');
    fs.mkdirSync(directory, { recursive: true });
    const file = path.join(directory, 'tts-debug.log');
    if (fs.existsSync(file) && fs.statSync(file).size > 262144) fs.writeFileSync(file, '');
    fs.appendFileSync(file, JSON.stringify({ utc: new Date().toISOString(), ...event }) + '\n');
  } catch { /* Diagnostic disk failure must not interrupt speech. */ }
}

const UPSTREAM = 'https://api.inworld.ai/tts/v1/voice:stream';
export const VOICE = Object.freeze({
  modelId: 'inworld-tts-2', voiceId: 'Chloe', deliveryMode: 'BALANCED',
  audioConfig: { audioEncoding: 'MP3', speakingRate: 1 },
  // Inworld auto-detects language when the language property is omitted.
});

class TtsError extends Error {
  constructor(status, code) { super(code); this.status = status; this.code = code; }
}
const AI_ACTIONS = ['none', 'open_notepad', 'open_calculator', 'open_browser', 'open_youtube', 'open_chatgpt', 'search', 'time', 'date', 'datetime', 'help'];
const AI_SCHEMA = {
  type: 'object', properties: { reply: { type: 'string' }, action: { type: 'string', enum: AI_ACTIONS }, query: { type: 'string' } },
  required: ['reply', 'action', 'query'], additionalProperties: false,
};
async function requestJson(request, limit) {
  const chunks = []; let size = 0;
  for await (const chunk of request) { size += chunk.length; if (size > limit) throw new TtsError(413, 'AI_INPUT_LIMIT'); chunks.push(chunk); }
  try { return JSON.parse(Buffer.concat(chunks).toString('utf8')); } catch { throw new TtsError(400, 'AI_INVALID_REQUEST'); }
}
async function boundedText(response, limit) {
  if (!response.body) return '';
  const reader = response.body.getReader(); const chunks = []; let size = 0;
  try {
    while (true) {
      const { done, value } = await reader.read(); if (done) break;
      size += value.length; if (size > limit) throw new TtsError(502, 'GEMINI_INVALID_RESPONSE');
      chunks.push(Buffer.from(value));
    }
    return Buffer.concat(chunks).toString('utf8');
  } finally { await reader.cancel().catch(() => {}); reader.releaseLock(); }
}
function safeGeminiError(raw, status, key, messages) {
  // Never log raw bodies, headers, prompts, project IDs or arbitrary detail metadata.
  function clean(value) {
    let text = typeof value === 'string' ? value : '';
    for (const secret of [key, encodeURIComponent(key), process.env.INWORLD_API_KEY].filter(Boolean)) text = text.split(secret).join('[redacted]');
    for (const message of messages) {
      for (const fragment of [message.content, ...message.content.split('\n')])
        if (fragment.length >= 8) text = text.split(fragment).join('[input redacted]');
    }
    return text.replace(/AIza[A-Za-z0-9_-]+/g, '[redacted]')
      .replace(/https?:\/\/[^\s"<>]+/g, '[URL omitted]')
      .replace(/(?:projects\/|project(?:[_ ]id)?[=: ]+)\S+/gi, '[project omitted]')
      .replace(/[\x00-\x1f\x7f]/g, ' ').slice(0, 1200);
  }
  let data; try { data = JSON.parse(raw).error; } catch { }
  if (!data || typeof data !== 'object') return { error: { code: status, status: 'UNKNOWN', message: 'Non-JSON provider error body omitted.', details: [] } };
  const details = [];
  for (const item of Array.isArray(data.details) ? data.details.slice(0, 8) : []) {
    if (item?.['@type'] === 'type.googleapis.com/google.rpc.RetryInfo' && /^\d+(?:\.\d+)?s$/.test(item.retryDelay ?? '')) details.push({ type: 'RetryInfo', retryDelay: item.retryDelay });
    if (item?.['@type'] === 'type.googleapis.com/google.rpc.ErrorInfo') details.push({ type: 'ErrorInfo', reason: clean(item.reason), domain: clean(item.domain) });
    if (item?.['@type'] === 'type.googleapis.com/google.rpc.QuotaFailure') details.push({ type: 'QuotaFailure', violations: (item.violations ?? []).length });
  }
  return { error: { code: Number.isInteger(data.code) ? data.code : status, status: /^[A-Z_]{1,60}$/.test(data.status ?? '') ? data.status : 'UNKNOWN', message: clean(data.message), details } };
}
function geminiHttpError(status) {
  return new TtsError(status === 429 ? 429 : 502, status === 401 || status === 403 ? 'GEMINI_AUTH_FAILED' :
    status === 404 ? 'GEMINI_MODEL_UNAVAILABLE' : status === 429 ? 'GEMINI_RATE_LIMIT' :
    [408, 500, 502, 503, 504].includes(status) ? 'GEMINI_UNAVAILABLE' : status === 400 ? 'GEMINI_REQUEST_REJECTED' : 'GEMINI_FAILED');
}
function providerRetryDelay(response, body) {
  const header = response.headers.get('retry-after');
  let delay = header == null ? 0 : /^\d+(?:\.\d+)?$/.test(header) ? Number(header) * 1000 : Date.parse(header) - Date.now();
  for (const detail of body.error.details ?? []) if (detail.type === 'RetryInfo') delay = Math.max(delay || 0, parseFloat(detail.retryDelay) * 1000);
  return Number.isFinite(delay) ? Math.max(0, delay) : 0;
}
async function serveAi(request, response, { geminiKey, fetchImpl, logImpl, controllers, timeoutMs, geminiAttemptTimeoutMs, retryWaitImpl, retryRandomImpl }) {
  if (!geminiKey?.trim()) return fail(response, 503, 'GEMINI_NOT_CONFIGURED');
  const controller = new AbortController(); controllers.add(controller);
  let timedOut = false;
  const requestId = randomUUID(), timer = setTimeout(() => { timedOut = true; controller.abort(); }, timeoutMs);
  const disconnected = () => { if (!response.writableEnded) controller.abort(); };
  response.on('close', disconnected);
  const started = Date.now(); let model = '';
  try {
    const input = await requestJson(request, 300000); model = input.model;
    if (!/^gemini-[a-z0-9.-]+$/.test(model ?? '') || !Array.isArray(input.messages) || input.messages.length < 2 || input.messages.length > 202)
      throw new TtsError(400, 'AI_INVALID_REQUEST');
    let instruction = '', characters = 0; const contents = [];
    for (const message of input.messages) {
      if (!['system', 'user', 'assistant'].includes(message?.role) || typeof message.content !== 'string' || message.content.length > 20000)
        throw new TtsError(400, 'AI_INVALID_REQUEST');
      characters += message.content.length;
      if (message.role === 'system') instruction += message.content;
      else contents.push({ role: message.role === 'assistant' ? 'model' : 'user', parts: [{ text: message.content }] });
    }
    if (characters > 68000 || contents.at(-1)?.role !== 'user') throw new TtsError(413, 'AI_INPUT_LIMIT');
    logImpl({ stage: 'gemini_request', requestId, model, historyMessages: contents.length - 1, inputCharacters: characters });
    const endpoint = 'https://generativelanguage.googleapis.com/v1beta/models/' + encodeURIComponent(model) + ':generateContent';
    const options = {
      method: 'POST',
      headers: { 'x-goog-api-key': geminiKey.trim(), 'Content-Type': 'application/json' },
      body: JSON.stringify({ contents, systemInstruction: { parts: [{ text: instruction }] },
        generationConfig: { maxOutputTokens: 4096, thinkingConfig: { thinkingLevel: 'low' }, responseFormat: { text: { mimeType: 'APPLICATION_JSON', schema: AI_SCHEMA } } } }),
    };
    let raw;
    for (let attempt = 1; attempt <= 4; attempt++) {
      controller.signal.throwIfAborted();
      const attemptController = new AbortController(); let attemptTimedOut = false;
      const abortAttempt = () => attemptController.abort(); controller.signal.addEventListener('abort', abortAttempt, { once: true });
      const attemptTimer = setTimeout(() => { attemptTimedOut = true; attemptController.abort(); }, geminiAttemptTimeoutMs);
      let failure, retry = false, requestedDelay = 0;
      try {
        const upstream = await fetchImpl(endpoint, { ...options, signal: attemptController.signal });
        logImpl({ stage: 'gemini_http', requestId, model, attempt, status: upstream.status });
        response.setHeader('X-Shruti-Gemini-Status', String(upstream.status));
        if (upstream.ok) { raw = await boundedText(upstream, 1000000); break; }
        const errorBody = safeGeminiError(await boundedText(upstream, 65536), upstream.status, geminiKey.trim(), input.messages);
        logImpl({ stage: 'gemini_provider_error', requestId, model, attempt, httpStatus: upstream.status, body: errorBody });
        failure = geminiHttpError(upstream.status);
        retry = [408, 429, 500, 502, 503, 504].includes(upstream.status);
        // A daily quota cannot recover on a seconds-long retry schedule.
        if (upstream.status === 429 && /daily|per.?day|quota_exceeded/i.test(errorBody.error.message + ' ' + errorBody.error.details.map(d => d.reason ?? '').join(' '))) retry = false;
        requestedDelay = providerRetryDelay(upstream, errorBody);
      } catch (error) {
        controller.signal.throwIfAborted();
        if (error instanceof TtsError) throw error;
        failure = new TtsError(502, attemptTimedOut ? 'GEMINI_TIMED_OUT' : 'GEMINI_NETWORK_FAILED');
        retry = true;
        logImpl({ stage: 'gemini_attempt_failed', requestId, model, attempt, code: failure.code });
      } finally { clearTimeout(attemptTimer); controller.signal.removeEventListener('abort', abortAttempt); }
      if (!retry || attempt === 4) throw failure;
      const delayMs = Math.max(1000 * 2 ** (attempt - 1) + Math.floor(Math.min(1, Math.max(0, retryRandomImpl())) * 250), requestedDelay);
      if (Date.now() - started + delayMs >= timeoutMs) throw failure; // Never shorten Google's Retry-After to fit our budget.
      logImpl({ stage: 'gemini_retry', requestId, model, attempt, nextAttempt: attempt + 1, delayMs, code: failure.code });
      await retryWaitImpl(delayMs, undefined, { signal: controller.signal });
    }
    // Bound provider data and never forward arbitrary bodies, thoughts or signatures to logs.
    let data; try { data = JSON.parse(raw); } catch { throw new TtsError(502, 'GEMINI_INVALID_RESPONSE'); }
    const candidate = data.candidates?.[0];
    if (data.promptFeedback?.blockReason || !candidate || ['SAFETY', 'RECITATION', 'PROHIBITED_CONTENT'].includes(candidate.finishReason)) throw new TtsError(502, 'GEMINI_BLOCKED');
    if (candidate.finishReason !== 'STOP') throw new TtsError(502, 'GEMINI_INCOMPLETE');
    const text = (candidate.content?.parts ?? []).filter(part => !part.thought && typeof part.text === 'string').map(part => part.text).join('');
    let answer; try { answer = JSON.parse(text); } catch { throw new TtsError(502, 'GEMINI_INVALID_RESPONSE'); }
    if (typeof answer.reply !== 'string' || !answer.reply.trim() || answer.reply.length > 4000 || !AI_ACTIONS.includes(answer.action) ||
        typeof answer.query !== 'string' || answer.query.length > 1000 || /[\x00-\x1f]/.test(answer.query)) throw new TtsError(502, 'GEMINI_INVALID_RESPONSE');
    logImpl({ stage: 'gemini_completed', requestId, model, servedModel: /^gemini-[a-z0-9.-]+$/.test(data.modelVersion ?? '') ? data.modelVersion : model, finishReason: 'STOP', answerCharacters: answer.reply.length, action: answer.action,
      elapsedMs: Date.now() - started, inputTokens: data.usageMetadata?.promptTokenCount ?? 0, outputTokens: data.usageMetadata?.candidatesTokenCount ?? 0 });
    response.writeHead(200, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
    response.end(JSON.stringify({ reply: answer.reply.trim(), action: answer.action, query: answer.query, model, finishReason: 'STOP' }));
  } catch (error) {
    const code = error instanceof TtsError ? error.code : controller.signal.aborted ? timedOut ? 'GEMINI_TIMED_OUT' : 'GEMINI_CANCELLED' : 'GEMINI_NETWORK_FAILED';
    logImpl({ stage: 'gemini_failed', requestId, model: /^gemini-[a-z0-9.-]+$/.test(model) ? model : 'invalid', code, elapsedMs: Date.now() - started });
    fail(response, error instanceof TtsError ? error.status : 502, code);
  } finally { clearTimeout(timer); response.off('close', disconnected); controllers.delete(controller); }
}
function fail(response, status, code) {
  if (response.destroyed) return;
  if (response.headersSent) { response.destroy(); return; }
  response.writeHead(status, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
  response.end(JSON.stringify({ error: code }));
}

export async function* decodeAudio(body) {
  if (!body) throw new TtsError(502, 'EMPTY_UPSTREAM');
  const reader = body.getReader();
  const decoder = new TextDecoder('utf-8', { fatal: true });
  let pending = '', bytes = 0;
  function parse(line) {
    if (!line.trim()) return null;
    let message;
    try { message = JSON.parse(line); } catch { throw new TtsError(502, 'INVALID_UPSTREAM'); }
    if (message.error) throw new TtsError(502, 'PROVIDER_STREAM_ERROR');
    const audio = message.result?.audioContent;
    if (audio == null || audio === '') return null; // Usage/timestamp-only records are valid.
    if (typeof audio !== 'string' || audio.length > 2_000_000 || audio.length % 4 !== 0 ||
        !/^[A-Za-z0-9+/]*={0,2}$/.test(audio))
      throw new TtsError(502, 'INVALID_AUDIO');
    const chunk = Buffer.from(audio, 'base64');
    if (chunk.toString('base64') !== audio) throw new TtsError(502, 'INVALID_AUDIO');
    bytes += chunk.length;
    if (bytes > 16_000_000) throw new TtsError(502, 'AUDIO_LIMIT');
    return chunk;
  }
  try {
    while (true) {
      const { value, done } = await reader.read();
      pending += done ? decoder.decode() : decoder.decode(value, { stream: true });
      let boundary;
      while ((boundary = pending.indexOf('\n')) !== -1) {
        const line = pending.slice(0, boundary); pending = pending.slice(boundary + 1);
        const audio = parse(line); if (audio?.length) yield audio;
      }
      if (pending.length > 2_000_000) throw new TtsError(502, 'RECORD_LIMIT');
      if (done) break;
    }
    const last = parse(pending); if (last?.length) yield last;
    if (!bytes) throw new TtsError(502, 'EMPTY_AUDIO');
  } finally {
    await reader.cancel().catch(() => {}); reader.releaseLock();
  }
}

async function requestText(request) {
  let size = 0; const chunks = [];
  for await (const chunk of request) {
    size += chunk.length;
    if (size > 32_000) throw new TtsError(413, 'TEXT_TOO_LARGE');
    chunks.push(chunk);
  }
  let parsed;
  try { parsed = JSON.parse(Buffer.concat(chunks).toString('utf8')); }
  catch { throw new TtsError(400, 'INVALID_JSON'); }
  if (typeof parsed?.text !== 'string' || !parsed.text.trim()) throw new TtsError(400, 'EMPTY_TEXT');
  if (parsed.text.length > 4000) throw new TtsError(413, 'TEXT_TOO_LARGE');
  return parsed.text.trim();
}

// Dependencies are injectable for tests only. The executable entrypoint fixes the provider URL.
export function createTtsServer({ apiKey = process.env.INWORLD_API_KEY, geminiKey = process.env.GEMINI_API_KEY, openRouterKey = process.env.OPENROUTER_API_KEY, sessionToken = process.env.SHRUTI_SESSION_TOKEN, fetchImpl = fetch, timeoutMs = 90_000, logImpl = safeLog,
  geminiAttemptTimeoutMs = 25_000, openRouterAttemptTimeoutMs = 30_000, retryWaitImpl = retryWait, retryRandomImpl = Math.random, localHeart = false } = {}) {
  let active = 0; const recent = []; const controllers = new Set();
  const server = http.createServer(async (request, response) => {
    response.setHeader('X-Content-Type-Options', 'nosniff');
    const expectedHost = '127.0.0.1:' + server.address().port;
    // This companion server is local-only; browser origins/preflights are never permitted.
    if (request.headers.host !== expectedHost || request.headers.origin || request.headers['sec-fetch-site'])
      return fail(response, 403, 'LOCAL_DESKTOP_ONLY');
    if (request.method === 'GET' && request.url === '/health') {
      response.writeHead(200, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
      return response.end(JSON.stringify({ service: 'shruti-tts', configured: Boolean(apiKey?.trim()), geminiConfigured: Boolean(geminiKey?.trim()), openRouterConfigured: Boolean(openRouterKey?.trim()), sessionProtected: Boolean(sessionToken), aiProtocol: 1, openRouterProtocol: 1, pid: process.pid, parentPid: process.ppid }));
    }
    if (request.method !== 'POST' || !['/tts', '/tts-local', '/ai', '/ai/openrouter'].includes(request.url)) return fail(response, 404, 'NOT_FOUND');
    if (request.url === '/tts-local' && !localHeart) return fail(response, 403, 'LOCAL_VOICE_REQUIRED');
    if(sessionToken){
      const supplied=request.headers['x-shruti-session'];
      const expected=Buffer.from(sessionToken), actual=Buffer.from(typeof supplied==='string'?supplied:'');
      if(actual.length!==expected.length || !timingSafeEqual(actual,expected))return fail(response,401,'SESSION_AUTH_REQUIRED');
    }
    if (request.headers['x-shruti-client'] !== 'winforms-v1' || !/^application\/json(?:;|$)/i.test(request.headers['content-type'] ?? ''))
      return fail(response, 403, 'DESKTOP_HEADER_REQUIRED');
    if (request.url === '/ai/openrouter') {
      const now = Date.now(); while (recent.length && now - recent[0] > 60000) recent.shift();
      if (active >= 2 || recent.length >= 20) return fail(response, 429, 'OPENROUTER_RATE_LIMIT');
      active++; recent.push(now);
      try { await serveOpenRouter(request, response, { openRouterKey, fetchImpl, logImpl, controllers, timeoutMs, openRouterAttemptTimeoutMs, retryWaitImpl, retryRandomImpl }); } finally { active--; }
      return;
    }
    if (request.url === '/ai') {
      const now = Date.now(); while (recent.length && now - recent[0] > 60000) recent.shift();
      if (active >= 2 || recent.length >= 20) return fail(response, 429, 'GEMINI_RATE_LIMIT');
      active++; recent.push(now);
      try { await serveAi(request, response, { geminiKey, fetchImpl, logImpl, controllers, timeoutMs, geminiAttemptTimeoutMs, retryWaitImpl, retryRandomImpl }); } finally { active--; }
      return;
    }
    if (!localHeart && !apiKey?.trim()) return fail(response, 503, 'TTS_NOT_CONFIGURED');
    const now = Date.now(); while (recent.length && now - recent[0] > 60_000) recent.shift();
    if (active >= 2 || recent.length >= 20) return fail(response, 429, 'LOCAL_RATE_LIMIT');
    active++;
    const requestId = randomUUID(); let audioChunks = 0, audioBytes = 0;
    response.setHeader('X-Shruti-Request-Id', requestId);
    const controller = new AbortController(); controllers.add(controller);
    let timer = setTimeout(() => controller.abort(new Error('TTS timeout')), timeoutMs);
    const disconnect = () => { if (!response.writableEnded) controller.abort(); };
    response.on('close', disconnect);
    try {
      const text = await requestText(request); recent.push(now);
      // Streaming backpressure can last as long as speech playback for a detailed answer.
      // Keep the existing generation allowance and add a conservative spoken-duration allowance.
      clearTimeout(timer); timer = setTimeout(() => controller.abort(new Error('TTS timeout')), timeoutMs + text.length * 1000 / 8);
      logImpl({ stage: 'text_received', requestId, characters: text.length });
      if(localHeart) {
        for await(const chunk of heartAudio(text,controller.signal)) {
          if(!response.headersSent)response.writeHead(200,{'Content-Type':'audio/mpeg','Cache-Control':'no-store','X-Shruti-Voice':'Heart'});
          if(!response.write(chunk))await once(response,'drain',{signal:controller.signal});
          audioChunks++;audioBytes+=chunk.length;
        }
        logImpl({stage:'stream_complete',provider:'Heart',requestId,audioChunks,audioBytes});response.end();return;
      }
      const upstream = await fetchImpl(UPSTREAM, {
        method: 'POST', signal: controller.signal,
        headers: { Authorization: 'Basic ' + apiKey.trim(), 'Content-Type': 'application/json', Accept: 'application/json' },
        body: JSON.stringify({ ...VOICE, text }),
      });
      // Numeric provider status is safe; provider bodies and credentials are never forwarded.
      response.setHeader('X-Shruti-Upstream-Status', String(upstream.status));
      if (!upstream.ok) {
        await upstream.body?.cancel().catch(() => {});
        const status = upstream.status;
        throw new TtsError(status === 429 ? 429 : 502,
          status === 401 || status === 403 ? 'PROVIDER_AUTH_FAILED' : status === 429 ? 'PROVIDER_RATE_LIMIT' :
          status === 400 || status === 422 ? 'PROVIDER_REQUEST_REJECTED' : status === 404 ? 'PROVIDER_RESOURCE_NOT_FOUND' : 'PROVIDER_FAILED');
      }
      for await (const chunk of decodeAudio(upstream.body)) {
        if (controller.signal.aborted) throw controller.signal.reason;
        if (!response.headersSent) response.writeHead(200, {
          'Content-Type': 'audio/mpeg', 'Cache-Control': 'no-store', 'X-Accel-Buffering': 'no',
        });
        if (!response.write(chunk)) await once(response, 'drain', { signal: controller.signal });
        audioChunks++; audioBytes += chunk.length;
      }
      logImpl({ stage: 'stream_complete', requestId, audioChunks, audioBytes });
      response.end();
    } catch (error) {
      // Never return provider response bodies, request text, credentials, or stack traces.
      const code = error instanceof TtsError ? error.code : controller.signal.aborted ? 'TTS_CANCELLED_OR_TIMED_OUT' : 'TTS_NETWORK_FAILED';
      logImpl({ stage: 'stream_failed', requestId, code, audioChunks, audioBytes, aborted: controller.signal.aborted });
      fail(response, error instanceof TtsError ? error.status : 502, code);
    } finally {
      clearTimeout(timer); response.off('close', disconnect); controllers.delete(controller); active--;
    }
  });
  server.requestTimeout = 15_000; server.headersTimeout = 10_000;
  server.on('close', () => { for (const controller of controllers) controller.abort(); });
  return server;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  if(!/^[a-f0-9]{32}$/i.test(process.env.SHRUTI_SESSION_TOKEN ?? '')){
    console.error('Start the backend using Start-Shruti.ps1; a per-launch local session is required.');
    process.exit(1);
  }
  const settingsPath=new URL('../voice-settings.json',import.meta.url);
  const voiceSettings=fs.existsSync(settingsPath)?JSON.parse(fs.readFileSync(settingsPath,'utf8')):{Provider:'Inworld'};
  if(!['Heart','Inworld'].includes(voiceSettings.Provider))throw Error('Choose Heart or Inworld in voice-settings.json');
  const server = createTtsServer({localHeart:voiceSettings.Provider==='Heart'});
  server.on('error', () => { console.error('TTS backend could not start. Check whether port 17861 is already in use.'); process.exitCode = 1; });
  server.listen(17861, '127.0.0.1', () => console.log('Shruti TTS backend listening on 127.0.0.1:17861.'));
  const shutdown = () => { server.close(); server.closeAllConnections(); };
  process.on('SIGINT', shutdown); process.on('SIGTERM', shutdown);
}
