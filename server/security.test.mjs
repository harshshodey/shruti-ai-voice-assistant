import test from 'node:test';
import assert from 'node:assert/strict';
import { once } from 'node:events';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { createTtsServer } from './server.mjs';

test('per-launch session rejects other local callers before provider access', async () => {
  let calls=0;const token='unit-test-local-session';
  const server=createTtsServer({sessionToken:token,apiKey:'test-only',geminiKey:'test-only',openRouterKey:'test-only',logImpl:()=>{},fetchImpl:async()=>{calls++;throw new Error('Must not contact providers');}});
  server.listen(0,'127.0.0.1');await once(server,'listening');const url='http://127.0.0.1:'+server.address().port;
  try{
    const health=await (await fetch(url+'/health')).json();assert.equal(health.sessionProtected,true);assert.equal(JSON.stringify(health).includes(token),false);
    for(const route of ['/tts','/ai','/ai/openrouter'])for(const supplied of ['', 'different-session']){
      const response=await fetch(url+route,{method:'POST',headers:{'Content-Type':'application/json','X-Shruti-Client':'winforms-v1','X-Shruti-Session':supplied},body:'{}'});
      assert.equal(response.status,401);assert.deepEqual(await response.json(),{error:'SESSION_AUTH_REQUIRED'});
    }
    const accepted=await fetch(url+'/tts',{method:'POST',headers:{'Content-Type':'application/json','X-Shruti-Client':'winforms-v1','X-Shruti-Session':token},body:'{}'});
    assert.equal(accepted.status,400);assert.equal((await accepted.json()).error,'EMPTY_TEXT');assert.equal(calls,0);
  }finally{server.closeAllConnections();await new Promise(resolve=>server.close(resolve));}
});

test('standalone production entrypoint refuses to run without launcher session',()=>{
  const result=spawnSync(process.execPath,[fileURLToPath(new URL('./server.mjs',import.meta.url))],{env:{PATH:process.env.PATH,SHRUTI_SESSION_TOKEN:''},encoding:'utf8',timeout:5000});
  assert.equal(result.status,1);assert.match(result.stderr,/per-launch local session/);
});
