// Exercise the dashboard's real format checks with deterministic browser responses.
// Run with node tests/browser-check.mjs, no package installation required.
import {readFileSync} from 'node:fs';
import {runInNewContext} from 'node:vm';
import assert from 'node:assert/strict';

const html=readFileSync(new URL('../src/settings.html',import.meta.url),'utf8');
const code=html.slice(html.indexOf(' function support('),html.indexOf(' function describe('));
const clip={File:'example.mp4',ItemId:'id'};
const info={Video:'h264',Profile:'High',PixelFormat:'yuv420p',Level:41,Audio:'aac',AudioProfile:'LC',Channels:2,Ticks:55054999};
const context={tracks:new Map([['id',info]]),tested:new Map(),norm:x=>x,inventory:{},probe:{
 canPlayType(mime){assert.equal(mime,'video/mp4; codecs="avc1.640029, mp4a.40.2"');return 'probably'}
}};
runInNewContext(code,context);
const inspect=()=>context.inspect(clip);
assert.equal(inspect().attention,false);
assert.equal(inspect().message,'Direct Play likely');
assert.equal(context.support({...info,Audio:'ac3'}),'');
assert.equal(context.support({...info,Level:undefined}),'');
assert.equal(context.support({...info,PixelFormat:'yuv420p10le'}),'');
info.Stale=true;
assert.match(inspect().reasons[0],/Rescan/);
info.Stale=false;
context.probe.canPlayType=()=>'maybe';
assert.equal(inspect().attention,true);
context.tested.set('id','ok');
assert.equal(inspect().attention,false);
info.Ticks=40040000;
assert.match(inspect().note,/Under 5 s/);
assert.equal(inspect().attention,true);
info.Ticks=55054999;
context.tested.set('id','failed');
assert.equal(inspect().attention,true);
context.inventory.Missing=[clip.File];
assert.equal(inspect().note,'Missing file');
console.log('Browser estimate, stale data, short clip and preview outcomes passed');
context.inventory.Missing=[];
context.tested.set('id','ok');
for(const [ticks,expected] of [[40039999,0],[50000000,1],[54999999,2],[55055000,2]]){
 info.Ticks=ticks;
 assert.equal(inspect().priority,expected);
 assert.equal(inspect().attention,expected!==2);
}
console.log('Duration thresholds and one-tick rounding passed');
