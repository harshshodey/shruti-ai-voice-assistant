const all=s=>document.querySelectorAll(s),one=s=>document.querySelector(s);
for(const bars of all('.bars')) for(const height of [6,14,22,11,18,8,4]){
 const bar=document.createElement('i');bar.style.height=height+'px';bars.append(bar)
}
const quotes=[one('q').textContent,'Set a timer for ten seconds.','Arrange Chrome and Calculator side by side.','Which alarms do I have scheduled?','Explain a variable in programming.'];
let index=0;
all('.sample button').forEach((b,i)=>b.onclick=()=>{
 index=(index+(i?1:-1)+quotes.length)%quotes.length;
 one('q').textContent=quotes[index];
});
const dialog=one('dialog'),steps=[
 ['Start listening','Open Shruti from Start. Finish the welcome guide, then tap Left Alt or say “Hey Shruti.”'],
 ['Find the controls','Right-click the pink orb near the Windows clock to change wake listening or open the voice guide.'],
 ['Try a timer','Say “Set a timer for ten seconds.” Pause for three seconds. Press Ctrl + Shift + F12 to check what Shruti heard.']
];
let step=0;
function show(n){
 step=(n+steps.length)%steps.length;
 one('#step').textContent=steps[step][0];one('dialog p').textContent=steps[step][1];
 one('dialog img').src='welcome-'+(step+1)+'.png';
 one('dialog img').alt='Shruti welcome screen '+(step+1);
 one('dialog span').textContent=(step+1)+' / 3';
}
one('.tour').onclick=e=>{if(dialog.showModal){e.preventDefault();show(0);dialog.showModal()}};
one('.close').onclick=()=>dialog.close();
all('dialog .controls button').forEach((b,i)=>b.onclick=()=>show(step+(i?1:-1)));
dialog.onkeydown=e=>{if(e.key==='ArrowRight')show(step+1);if(e.key==='ArrowLeft')show(step-1)};
const c=one('canvas'),ctx=c.getContext('2d');
function draw(){
 const w=c.clientWidth,h=c.clientHeight,d=Math.min(devicePixelRatio,2);
 c.width=w*d;c.height=h*d;ctx.scale(d,d);
 let seed=41;const rnd=()=>((seed=seed*16807%2147483647)/2147483647);
 for(let i=0;i<480;i++){
 const x=rnd()*w,y=rnd()*h,r=rnd()**4*1.4+.28;
 ctx.fillStyle='rgba(255,206,247,'+(rnd()*.72)+')';
 ctx.beginPath();ctx.arc(x,y,r,0,7);ctx.fill()
 }
 for(let i=0;i<55;i++){
 const p=i/55;ctx.beginPath();ctx.moveTo(0,h*(.49+.26*p));
 ctx.bezierCurveTo(w*.25,h*(.46+.54*p),w*.28,h*(.95-.31*p),w*.54,h*(.63+.1*p));
 ctx.bezierCurveTo(w*.79,h*(.18+.67*p),w*.78,h*(.72-.55*p),w,h*(.34+.3*p));
 ctx.strokeStyle='rgba(243,137,223,'+(.045+.17*(1-p)**4)+')';ctx.lineWidth=.85;ctx.stroke()
 }
}
draw();window.addEventListener('resize',draw);
