import {execFile} from 'node:child_process';

import {readFile} from 'node:fs/promises';

import {join} from 'node:path';
import {setTimeout as sleep} from 'node:timers/promises';
import {promisify} from 'node:util';

// Only these local presets can reach run.ps1. The model never supplies shell arguments.
const plans = {
  king: ['史莱姆王，三层平台', 'king 100 -Rows 3'],
  eye: ['克苏鲁之眼，法杖绕平台', 'eye 237'],
  brain: ['克苏鲁之脑，火绒狐和草剑', 'brain 135 -Sword'],
  worm: ['世界吞噬怪，地下换装和史莱姆鞍', 'worm 237 -Underground -Loadouts -Saddle'],
  bee: ['蜂王，克盾应急', 'bee 371 -Shield'],
  skel: ['骷髅王，星星炮', 'skel 237 -Rows 5 -Opening star -Mid -Saddle -Shield'],
  wall: ['血肉墙，星星炮马拉松', 'wall 135 -Dodge -SandBridge -Gap 12 -Opening star'],
  queen: ['史莱姆皇后，三切鞭', 'queen 244 -Opening triple -Dodge'],
  destroyer_circuit: ['毁灭者，机关速杀', 'destroyer 329 -Circuit'],
  destroyer_mage: ['毁灭者，常规法师无机关', 'destroyer 329 -Opening mage'],
  twins: ['双子魔眼，远法近鞭', 'twins 171'],
  prime: ['机械骷髅王，邪恶三叉戟', 'prime 144 -Opening trident'],
  duke: ['猪龙鱼公爵，海上走位', 'duke 156'],
  plant: ['世纪之花，彩虹魔杖', 'plant 153 -Opening rainbow'],
  golem: ['石巨人，幽灵法杖', 'golem 156'],
  cultist: ['拜月教徒，电弧涌动', 'cultist 159 -Opening arc'],
  empress: ['白天光之女皇，星云烈焰跑马', 'empress 172 -Sprint'],
  moon: ['月亮领主，星云烈焰外圈', 'moon 172 -Sprint'],
};

export const bossPrompt='你是泰拉瑞亚大师单人试验场的指挥。只有明确要求开战时，按目标和限制选一种支持的打法，调用一次 boss_fight。仅讨论、目标不在清单、限制无法满足或要求打多场时，先说明或澄清，不开战。Bot 负责备战和逐帧操作。按战报简述打法、胜负、战斗秒数、受击次数和剩余生命。玩家剩余生命只报单个整数，禁止补写上限、斜杠、百分比或满血推断。没有结算不能报胜，只有胜利存活且受击为零才是无伤。禁止自动重试。';
export const bossTool=['boss_fight','独立大师试验场，一次选一套打法，返回结算。'+
  Object.entries(plans).map(([id,[label]])=>id+'='+label).join('；'),
  {plan:{type:'string',enum:Object.keys(plans),required:true}}];

export function result(log,boss,pid) {
  if(!log?.includes('\n')) return;
  if(log.split(/\s+/,3)[2]!==boss || !/^\d+ TEST /.test(log)) throw Error('战报与本场目标不符');
  if(/^\d+ ABORT /m.test(log)) throw Error('试验场准备失败');
  const end=log.match(/^\d+ END won=(True|False) p1=False dead=(True|False) hits=(\d+) min=-?\d+ hp=(-?\d+) remaining=(-?\d+) ticks=(\d+) shots=\d+ pots=\d+\r?\n/m);
  if(!end) return;
  const order=Array.from(log.matchAll(/^\d+ (TEST|RUN|START|END) /gm),m=>m[1]);
  if(order.join(' ')!=='TEST RUN START END') throw Error('战报顺序错误或混入其他场次');
  if(Number(log.match(/^\d+ RUN pid=(\d+) /m)?.[1])!==pid) throw Error('战报与本次启动不符');
  if(!/^\d+ START master=True /m.test(log)) throw Error('未确认大师难度');
  const [,won,dead,hits,hp,left,ticks]=end;
  if(ticks==='0') throw Error('未记录到有效战斗');
  return '大师，'+(won==='True'?'已击杀':'未击杀')+'，'+(dead==='True'?'阵亡':'存活')+
    '，战斗 '+ticks+' 帧（'+(ticks/60).toFixed(2)+' 秒），受击 '+hits+' 次，玩家剩余生命 '+hp+' 点（上限未记录，只报单个整数），Boss 剩余生命 '+left;
}

let issued=false;
export async function fight(plan,signal,replay=false) {
  if(typeof plan!=='string' || !Object.hasOwn(plans,plan)) throw Error('未知打法');
  if(issued) throw Error('本次指挥已下令，不能再开一场');
  signal?.throwIfAborted();
  issued=true;
  const [label,command]=plans[plan];
  const args=command.split(' ');
  if(replay) {
    const examples=JSON.parse(await readFile(new URL('./examples.json',import.meta.url),'utf8'));
    const summary=result(examples[plan],args[0],1);
    if(!summary) throw Error('历史样本不完整');
    return '历史回放。'+label+'。'+summary;
  }
  const {stdout}=await promisify(execFile)('pwsh.exe',
    ['-NoProfile','-NonInteractive','-File',join(import.meta.dirname,'run.ps1'),...args,'-Once'],
    {windowsHide:true,timeout:90000,signal});
  const folder=stdout.match(/^Trial (.+)\r?$/m)?.[1];
  const pid=Number(stdout.match(/^Game (\d+)\r?$/m)?.[1]);
  if(!pid || !folder?.endsWith('-'+args[0]+'-'+args[1])) throw Error('未确认本次启动');
  const id=folder.split(/[\\/]/).pop();
  const deadline=Date.now()+420000;
  while(Date.now()<deadline) {
    await sleep(1000,undefined,{signal});
    const log=await readFile(join(folder,'fights.log'),'utf8').catch(e=>{
      if(e.code!=='ENOENT') throw e;
    });
    const summary=result(log,args[0],pid);
    if(summary) return label+'。'+summary+'。场次 '+id;
    try {process.kill(pid,0)} catch {throw Error('游戏在结算前退出，场次 '+id)}
  }
  throw Error('等待战报超时，场次 '+id);
}
