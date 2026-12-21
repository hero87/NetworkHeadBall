#!/usr/bin/env node
// Starts the built server, the network simulator and two automatic clients, lets them play, then checks the logs.
//
// Usage: node match-test.js --name rtt100 --rtt 100 --jitter 10 --loss 1 --seconds 60 [--shots 0.5] [--port 7800]
'use strict';
const { spawn } = require('child_process');
const fs = require('fs');
const path = require('path');

const args = {};
for (let i = 2; i < process.argv.length; i += 2) args[process.argv[i].replace(/^--/, '')] = process.argv[i + 1];
const root = path.resolve(__dirname, '..', '..');
const name = args.name || 'test';
const seconds = Number(args.seconds || 60);
const port = Number(args.port || 7800);
const relayPort = port + 1;
const out = path.resolve(args.out || path.join(root, 'Logs', 'claude', 'nettest', name));
fs.mkdirSync(out, { recursive: true });

const serverExe = path.join(root, 'Builds', 'HeadBall', 'Server', 'HeadBallServer.exe');
const clientExe = path.join(root, 'Builds', 'HeadBall', args.client || 'Client', 'HeadBall.exe');
const log = (file) => path.join(out, `${file}.log`);
const read = (file) => fs.existsSync(log(file)) ? fs.readFileSync(log(file), 'utf8') : '';
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const children = [];

function start(exe, parameters) {
  const child = spawn(exe, parameters, { stdio: 'ignore' });
  child.on('exit', (code) => { child.exited = true; child.code = code; });
  children.push(child);
  return child;
}
function client(id, extra = []) {
  const parameters = ['-screen-fullscreen', '0', '-screen-width', args.width || '960', '-screen-height', args.height || '540',
    '-connect', '127.0.0.1', '-port', String(relayPort), '-bot', '-netlog', '-logFile', log(id), ...extra, ...(args.extra ? args.extra.split(' ') : [])];
  if (args.shots) parameters.push('-shots', path.join(out, id), '-shotinterval', args.shots);
  return start(clientExe, parameters);
}
async function waitFor(file, text, timeout) {
  for (const end = Date.now() + timeout; Date.now() < end; await sleep(100)) if (read(file).includes(text)) return true;
  return false;
}

(async () => {
  for (const file of ['server', 'client1', 'client2']) fs.rmSync(log(file), { force: true });
  const failures = [];
  const server = start(serverExe, ['-batchmode', '-nographics', '-port', String(port), '-matchlog', '-logFile', log('server')]);
  if (!await waitFor('server', 'READY', 20000)) failures.push('server did not become ready');

  const relay = spawn(process.execPath, [path.join(__dirname, 'netsim.js'), '--listen', relayPort, '--target', `127.0.0.1:${port}`,
    '--rtt', args.rtt || 0, '--jitter', args.jitter || 0, '--loss', args.loss || 0].map(String));
  children.push(relay);
  relay.stdout.pipe(fs.createWriteStream(log('netsim')));

  const first = client('client1');
  const second = client('client2');
  await sleep(seconds * 1000);

  for (const [child, id] of [[server, 'server'], [first, 'client1'], [second, 'client2']]) if (child.exited) failures.push(`${id} exited early with code ${child.code}`);
  for (const child of children) child.kill();
  await sleep(500);

  // The same goals, in the same order, once each, on all three machines.
  const serverLog = read('server');
  const goals = [...serverLog.matchAll(/GOAL \w+ -> (\d+-\d+)/g)].map((match) => match[1]);
  const results = [...serverLog.matchAll(/FINISHED (.*)/g)].map((match) => match[1].trim());
  for (const id of ['client1', 'client2']) {
    const seen = [...read(id).matchAll(/phase=GoalScored tick=\d+ score=(\d+-\d+)/g)].map((match) => match[1]);
    const missing = goals.length - seen.length;
    // A goal in the very last moment may not have reached a client before it was closed.
    if (missing < 0 || missing > 1 || seen.some((score, index) => score !== goals[index])) failures.push(`${id} saw goals [${seen}] but the server scored [${goals}]`);
  }
  for (const id of ['server', 'client1', 'client2']) {
    const problems = read(id).split('\n').filter((line) => /Exception|\bERROR\b|Assertion failed|Crash!!!/.test(line) && !/d3d|Shader/i.test(line));
    if (problems.length > 0) failures.push(`${id}: ${problems.length} error lines, first: ${problems[0].trim()}`);
  }

  // Average the periodic quality lines, skipping the first one, which contains start-up.
  const summary = {};
  for (const id of ['client1', 'client2']) {
    const lines = read(id).split('\n').filter((line) => line.includes(' snapshots/s=')).slice(1);
    const mean = (pattern) => lines.length ? lines.reduce((sum, line) => sum + Number((line.match(pattern) || [0, 0])[1]), 0) / lines.length : NaN;
    const peak = (pattern) => Math.max(0, ...lines.map((line) => Number((line.match(pattern) || [0, 0])[1])));
    const channel = (key) => `${mean(new RegExp(`${key} corrected=([\\d.]+)`)).toFixed(1)}% avg ${mean(new RegExp(`${key} .*?avg=([\\d.]+)`)).toFixed(4)} max ${peak(new RegExp(`${key} .*?max=([\\d.]+)`)).toFixed(2)}`;
    summary[id] = { rtt: mean(/rtt=(\d+)/).toFixed(0), fps: mean(/fps=(\d+)/).toFixed(0), snapshots: mean(/snapshots\/s=([\d.]+)/).toFixed(1), replay: mean(/replay=([\d.]+)/).toFixed(1), own: channel('own'), rival: channel('rival'), ball: channel('ball') };
  }
  const missed = [...serverLog.matchAll(/missedInputs5s=(\d+)/g)].slice(3).map((match) => Number(match[1]));

  const merged = [...serverLog.matchAll(/mergedInputs5s=(\d+)/g)].slice(3).map((match) => Number(match[1]));

  console.log(`== ${name}: rtt +${args.rtt || 0} ms, jitter 0..${args.jitter || 0} ms, loss ${args.loss || 0} %, ${seconds} s`);
  for (const id of Object.keys(summary)) console.log(`   ${id}`, JSON.stringify(summary[id]));
  console.log(`   server: goals ${goals.length} [${goals.join(' ')}], finished matches [${results.join('; ')}], missed inputs per 5 s [${missed.join(' ')}], merged [${merged.join(' ')}]`);
  console.log(failures.length ? `   FAILED\n   - ${failures.join('\n   - ')}` : '   PASSED');
  process.exit(failures.length ? 1 : 0);
})();
