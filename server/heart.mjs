import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import path from 'node:path';
export async function* heartAudio(text, signal) {
  signal.throwIfAborted();
  const root=fileURLToPath(new URL('../',import.meta.url)),env={...process.env};
  for(const key of ['INWORLD_API_KEY','GEMINI_API_KEY','OPENROUTER_API_KEY','SHRUTI_SESSION_TOKEN'])delete env[key];
  const child=spawn(path.join(root,'runtime/kokoro-python/Scripts/python.exe'),['-u',path.join(root,'server/heart.py')],{cwd:root,env,windowsHide:true,stdio:['pipe','pipe','pipe']});
  let failed=false;
  const finished=new Promise(resolve=>{child.once('error',()=>{failed=true;resolve(-1);});child.once('close',resolve);});
  child.stderr.resume();child.stdin.on('error',()=>{});
  const stop=()=>child.kill();signal.addEventListener('abort',stop,{once:true});
  try {
    child.stdin.end(JSON.stringify({text}));let bytes=0;
    for await(const chunk of child.stdout){signal.throwIfAborted();bytes+=chunk.length;if(bytes>64*1024*1024)throw Error('Local audio limit');yield chunk;}
    const code=await finished;signal.throwIfAborted();
    if(failed || code!==0 || !bytes)throw Error('Local Heart synthesis failed');
  } finally {signal.removeEventListener('abort',stop);child.kill();await finished;}
}
