#!/usr/bin/env node
// UDP relay that makes a local connection behave like a bad internet connection.
//
//   client  ->  netsim (listen port)  ->  server (target port)
//
// Usage: node netsim.js --listen 7780 --target 127.0.0.1:7770 --rtt 100 --jitter 10 --loss 1
//   --rtt     added round trip time in ms (half in each direction)
//   --jitter  extra random one-way delay of 0..N ms per packet (also reorders packets)
//   --loss    chance in percent to drop a packet, per direction
//   --seed    makes the random numbers repeatable
'use strict';
const dgram = require('dgram');

const args = {};
for (let i = 2; i < process.argv.length; i += 2) args[process.argv[i].replace(/^--/, '')] = process.argv[i + 1];
const listenPort = Number(args.listen || 7780);
const [targetHost, targetPort] = (args.target || '127.0.0.1:7770').split(':');
const oneWay = Number(args.rtt || 0) / 2;
const jitter = Number(args.jitter || 0);
const loss = Number(args.loss || 0) / 100;

let state = Number(args.seed || 1) >>> 0;
function random() { // mulberry32
  state = (state + 0x6d2b79f5) >>> 0;
  let t = state;
  t = Math.imul(t ^ (t >>> 15), t | 1);
  t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
}

const stats = { up: 0, down: 0, upBytes: 0, downBytes: 0, dropped: 0 };

// Windows timers only fire about every 15 ms, which would add its own jitter. Polling the queue is precise.
const queue = [];
function schedule(send) {
  if (random() < loss) { stats.dropped++; return; }
  queue.push({ at: performance.now() + oneWay + random() * jitter, send });
}
function pump() {
  const now = performance.now();
  for (let i = 0; i < queue.length;) {
    if (queue[i].at <= now) queue.splice(i, 1)[0].send();
    else i++;
  }
  setImmediate(pump);
}

const front = dgram.createSocket('udp4');
const sessions = new Map();

front.on('message', (data, client) => {
  const key = `${client.address}:${client.port}`;
  let session = sessions.get(key);
  if (!session) {
    session = dgram.createSocket('udp4');
    session.on('message', (reply) => {
      stats.down++; stats.downBytes += reply.length;
      schedule(() => front.send(reply, client.port, client.address));
    });
    session.on('error', () => {});
    sessions.set(key, session);
    console.log(`new client ${key}`);
  }
  stats.up++; stats.upBytes += data.length;
  schedule(() => session.send(data, Number(targetPort), targetHost));
});
front.on('error', (error) => { console.error(error.message); process.exit(1); });
front.bind(listenPort, () => {
  console.log(`relaying :${listenPort} -> ${targetHost}:${targetPort}  rtt +${oneWay * 2} ms, jitter 0..${jitter} ms each way, loss ${loss * 100} %`);
  pump();
});

setInterval(() => {
  const seconds = 5;
  console.log(`up ${(stats.up / seconds).toFixed(0)}/s ${(stats.upBytes * 8 / seconds / 1000).toFixed(0)} kbps | down ${(stats.down / seconds).toFixed(0)}/s ${(stats.downBytes * 8 / seconds / 1000).toFixed(0)} kbps | dropped ${stats.dropped} | clients ${sessions.size}`);
  for (const key of Object.keys(stats)) stats[key] = 0;
}, 5000).unref();
