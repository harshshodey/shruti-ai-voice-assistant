import test from 'node:test';
import assert from 'node:assert/strict';
import {heartAudio} from './heart.mjs';
test('Heart rejects cancellation before starting synthesis',async()=>{
 const stop=new AbortController();stop.abort();
 await assert.rejects(async()=>{for await(const chunk of heartAudio('Hello.',stop.signal))assert.fail('Unexpected audio');});
});
test('Heart abort terminates an active local synthesis request',async()=>{
 const stop=new AbortController();const timer=setTimeout(()=>stop.abort(),300);
 try {await assert.rejects(async()=>{for await(const chunk of heartAudio('Hello, I am Shruti. '.repeat(100),stop.signal))assert.ok(chunk.length>0);});}
 finally {clearTimeout(timer);}
});
