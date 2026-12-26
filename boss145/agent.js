import {defineTool} from '@deepseek-ai/dsh-tools';
import {bossPrompt,bossTool,fight} from './command.js';

export const name='terra-boss';
export function apply(ctx) {
  const mode=process.env.TERRA_BOSS_MODE;
  if(mode!=='1' && mode!=='replay') return;
  const replay=mode==='replay';
  const [toolName,description,parameters]=bossTool;
  ctx.on('agent/created',({agent})=>{
    const scope=agent.ctx;
    scope.systemPrompt.suppressRuntimeContext?.();
    scope.systemPrompt.section({name:'deployment:persona-prefix',order:0,complete:true,
      text:bossPrompt+(replay?'\n当前是指挥演练。照常判断用户是否下令，工具只返回历史样本。汇报时注明历史回放，不声称启动了游戏。':'')});
    scope.tools.restrict({allow:[]});
    scope.tools.guard(exec=>exec.name===toolName?undefined:'仅允许 Boss 指挥工具');
    scope.tools.register(defineTool({
      name:toolName,description,parameters,timeoutMs:530000,
      output:{schema:{type:'object',additionalProperties:false,properties:{text:{type:'string',required:true}}},render:(_,v)=>[{type:'text',text:v.text}]},
      async execute({plan},exec) {
        try {return {text:await fight(plan,exec.signal,replay)}}
        catch(e) {
          if(exec.signal?.aborted) throw e;
          const reason=e.cmd||e.code?'请检查测试环境与本地战报。':e.message;
          return {text:'没有确认本场结果，勿重试。'+reason};
        }
      },
    }));
    const visible=scope.tools.getAll(agent);
    if(visible.length!==1 || visible[0].name!==toolName) throw Error('指挥会话的工具与预期不符');
  });
}
