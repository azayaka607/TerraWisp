import {bossTool, fight} from './boss145/command.js';

const plan = process.argv[2];
if (!plan) {
  console.log('node replay.js <plan>\n' + bossTool[1]);
} else if (!bossTool[2].plan.enum.includes(plan)) {
  console.error('未知打法。用 node replay.js 查看清单。');
  process.exitCode = 1;
} else {
  console.log(await fight(plan, undefined, true));
}
