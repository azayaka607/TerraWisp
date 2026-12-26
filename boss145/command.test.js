import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {bossTool,fight,result} from './command.js';

const start='0 TEST destroyer 134 329 3 16\n0 RUN pid=42 hold=False\n1 START master=True hp=480\n';
const end='50 END won=True p1=False dead=False hits=0 min=480 hp=480 remaining=0 ticks=49 shots=0 pots=40\n';
const parse=log=>result(log,'destroyer',42);
assert.equal(parse(start+end.trimEnd()),undefined);
assert.match(parse(start+end),/已击杀，存活.*49 帧（0.82 秒）.*受击 0 次/);
assert.match(parse(start+end.replace('hits=0','hits=2')),/受击 2 次/);
assert.match(parse(start+end.replace('won=True','won=False').replace('dead=False','dead=True')),/未击杀，阵亡/);
assert.throws(()=>parse(start.replace('destroyer','eye')+end),/目标/);
assert.throws(()=>parse(start.replace('42','43')+end),/启动/);
assert.throws(()=>parse(start.replace('master=True','master=False')+end),/大师/);
assert.throws(()=>parse(start+'2 ABORT invalid setup\n'),/准备失败/);
assert.throws(()=>parse(start+end.replace('ticks=49','ticks=0')),/有效战斗/);
assert.throws(()=>parse(start+end+start+end),/场次/);
assert.throws(()=>parse(start.split('1 START')[0]+end+'1 START master=True hp=480\n'),/顺序/);
assert.equal(parse(start+end.replace('p1=False','p1=True')),undefined);
assert.match(parse((start+end).replaceAll('\n','\r\n')),/0.82 秒/);
for(const plan of ['eye -Fast','constructor',null]) await assert.rejects(fight(plan),/未知打法/);
assert.equal(bossTool[0],'boss_fight');
assert.deepEqual(Object.keys(bossTool[2]),['plan']);
const launcher = await readFile(new URL('./run.ps1', import.meta.url), 'utf8');
for (const [file, size] of [['icon.png',80], ['icon_small.png',30]]) {
  const png = await readFile(new URL(file, import.meta.url));
  assert.equal(png.toString('hex', 0, 8), '89504e470d0a1a0a');
  assert.equal(png.readUInt32BE(16), size);
  assert.equal(png.readUInt32BE(20), size);
  assert(launcher.split('\n').some(line => line.startsWith('Copy-Item ') && line.includes('$PSScriptRoot\\' + file) && line.includes('$dest')),file);
}
const samples=JSON.parse(await readFile(new URL('./examples.json',import.meta.url),'utf8'));
assert.deepEqual(Object.keys(samples),bossTool[2].plan.enum);
for(const [plan,log] of Object.entries(samples)){
  const summary=result(log,plan.split('_')[0],1);
  assert.match(summary,/大师，(已击杀|未击杀).*受击 \d+ 次/);
}
const cancelled=AbortSignal.abort();
await assert.rejects(fight('eye',cancelled,true),{name:'AbortError'});
assert.match(await fight('destroyer_mage',undefined,true),/历史回放.*未击杀，阵亡.*受击 11 次/);
await assert.rejects(fight('king',undefined,true),/不能再开一场/);
console.log('Boss command checks passed · '+Object.keys(samples).length+' samples');
