#!/usr/bin/env node
// Checks joining and leaving with the real executables: no server, full server, crashed client, replacement, crashed server.
// Usage: node lifecycle-test.js [--port 7830]
'use strict';
const { spawn } = require('child_process');
const fs = require('fs');
const path = require('path');

const args = {};
for (let i = 2; i < process.argv.length; i += 2) args[process.argv[i].replace(/^--/, '')] = process.argv[i + 1];
const root = path.resolve(__dirname, '..', '..');
const port = Number(args.port || 7830);
const out = path.join(root, 'Logs', 'claude', 'nettest', 'lifecycle');
fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(out, { recursive: true });

const log = (id) => path.join(out, `${id}.log`);
const read = (id) => fs.existsSync(log(id)) ? fs.readFileSync(log(id), 'utf8') : '';
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const children = new Map();
let failed = 0;

function start(exe, id, parameters) {
  children.set(id, spawn(path.join(root, 'Builds', 'HeadBall', exe), [...parameters, '-logFile', log(id)], { stdio: 'ignore' }));
}
const server = (id, onPort) => start('Server/HeadBallServer.exe', id, ['-batchmode', '-nographics', '-port', String(onPort), '-matchlog']);
const client = (id, onPort) => start('Client/HeadBall.exe', id, ['-screen-fullscreen', '0', '-screen-width', '640', '-screen-height', '360',
  '-connect', '127.0.0.1', '-port', String(onPort), '-bot', '-netlog']);
const kill = (id) => children.get(id).kill();

async function expect(what, id, pattern, seconds, from = 0) {
  const begin = Date.now();
  while (Date.now() - begin < seconds * 1000) {
    if (pattern.test(read(id).slice(from))) {
      console.log(`   ok      ${what} (${((Date.now() - begin) / 1000).toFixed(1)} s)`);
      return;
    }
    await sleep(100);
  }
  failed++;
  console.log(`   FAILED  ${what}`);
}

(async () => {
  client('nobody', port + 5);
  server('server', port);
  await expect('server starts', 'server', /READY/, 20);
  client('blue', port);
  await expect('first client joins as blue', 'server', /joined as Blue/, 20);
  client('red', port);
  await expect('second client joins as red and the countdown starts', 'server', /joined as Red/, 20);
  client('third', port);
  await expect('third client is told that the match is full', 'third', /Offline: This match already has two players/, 20);
  await expect('client without a server reports it', 'nobody', /\[Session\] Offline: (No answer|Could not reach)/, 20);
  await expect('match is running', 'server', /Countdown -> Playing/, 10);

  let mark = read('server').length;
  kill('blue');
  await expect('crashed client is noticed and the match returns to warm-up', 'server', /-> Warmup/, 12, mark);
  await expect('remaining client returns to warm-up', 'red', /phase=Warmup/, 5);
  mark = read('server').length;
  client('blue2', port);
  await expect('replacement gets the free side and a new match starts', 'server', /joined as Blue[\s\S]*Countdown -> Playing/, 20, mark);

  server('duplicate', port);
  await expect('second server on the same port stops with an error', 'duplicate', /\[Server\] Stopped/, 15);

  kill('server');
  await expect('clients notice a lost server', 'red', /Offline: Connection to the server was lost/, 12);
  for (const child of children.values()) child.kill();
  await sleep(300);

  for (const id of ['server', 'blue', 'red', 'third', 'nobody', 'blue2'])
    if (/Exception/.test(read(id))) { failed++; console.log(`   FAILED  exception in ${id}.log`); }
  console.log(failed ? `== lifecycle: ${failed} FAILED` : '== lifecycle: PASSED');
  process.exit(failed ? 1 : 0);
})();
