/**
 * Battleship Online WebSocket Relay Server (Zero Dependencies - Pure Node.js)
 * Supports:
 *  - CREATE_ROOM (generates 6-char room code)
 *  - JOIN_ROOM (join by room code)
 *  - QUICK_MATCH (automatic matchmaking between online players)
 *  - Packet relaying (SYNC_ADMIN, READY, FIRE, SHOT_RESULT, REMATCH)
 *
 * Run locally:  node Server/relay_server.js
 * Deploy free:  Render / Railway / Fly.io / VPS (uses process.env.PORT || 8080)
 */

const http = require('http');
const crypto = require('crypto');

const PORT = parseInt(process.env.PORT || '8765', 10);
const WS_MAGIC_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';

const rooms = new Map(); // code -> { host: client, guest: client }
let quickMatchWaiting = null; // client waiting for quick match

function generateRoomCode() {
  const chars = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  let code = '';
  for (let i = 0; i < 6; i++) {
    code += chars[Math.floor(Math.random() * chars.length)];
  }
  return rooms.has(code) ? generateRoomCode() : code;
}

// --- Minimal RFC 6455 WebSocket Framing ---
function encodeWsFrame(text) {
  const payload = Buffer.from(text, 'utf8');
  const len = payload.length;
  let header;

  if (len < 126) {
    header = Buffer.alloc(2);
    header[0] = 0x81; // FIN + Text frame
    header[1] = len;
  } else if (len < 65536) {
    header = Buffer.alloc(4);
    header[0] = 0x81;
    header[1] = 126;
    header.writeUInt16BE(len, 2);
  } else {
    header = Buffer.alloc(10);
    header[0] = 0x81;
    header[1] = 127;
    header.writeBigUInt64BE(BigInt(len), 2);
  }
  return Buffer.concat([header, payload]);
}

function sendJson(client, obj) {
  if (!client || client.closed || !client.socket || client.socket.destroyed) return;
  try {
    client.socket.write(encodeWsFrame(JSON.stringify(obj)));
  } catch (_) {}
}

function sendPong(client, payload) {
  if (!client || client.closed || !client.socket || client.socket.destroyed) return;
  const len = payload ? payload.length : 0;
  const header = Buffer.alloc(2);
  header[0] = 0x8A; // FIN + Pong
  header[1] = len;
  try {
    client.socket.write(len > 0 ? Buffer.concat([header, payload]) : header);
  } catch (_) {}
}

function cleanupClient(client) {
  if (client.closed) return;
  client.closed = true;

  if (quickMatchWaiting === client) {
    quickMatchWaiting = null;
  }

  if (client.roomCode) {
    const room = rooms.get(client.roomCode);
    if (room) {
      const peer = room.host === client ? room.guest : room.host;
      if (peer && !peer.closed) {
        sendJson(peer, { type: 'PEER_LEFT', payload: 'คู่ต่อสู้ออกจากห้องแล้ว' });
        peer.roomCode = null;
      }
      rooms.delete(client.roomCode);
    }
    client.roomCode = null;
  }
}

function handleMessage(client, rawText) {
  let msg;
  try {
    msg = JSON.parse(rawText);
  } catch (_) {
    return;
  }
  if (!msg || !msg.type) return;

  switch (msg.type) {
    case 'CREATE_ROOM': {
      leaveCurrentRoom(client);
      const code = generateRoomCode();
      rooms.set(code, { host: client, guest: null });
      client.roomCode = code;
      client.role = 'host';
      sendJson(client, { type: 'ROOM_CREATED', payload: code });
      console.log(`[Relay] Room created: ${code}`);
      break;
    }

    case 'JOIN_ROOM': {
      leaveCurrentRoom(client);
      const code = String(msg.payload || '').trim().toUpperCase();
      const room = rooms.get(code);
      if (!room) {
        sendJson(client, { type: 'ERROR', payload: `ไม่พบห้องรหัส "${code}"` });
        return;
      }
      if (room.guest) {
        sendJson(client, { type: 'ERROR', payload: `ห้อง "${code}" เต็มแล้ว` });
        return;
      }
      room.guest = client;
      client.roomCode = code;
      client.role = 'client';
      sendJson(room.host, { type: 'MATCH_FOUND', payload: 'HOST:' + code });
      sendJson(room.guest, { type: 'MATCH_FOUND', payload: 'CLIENT:' + code });
      console.log(`[Relay] Room ${code} matched!`);
      break;
    }

    case 'QUICK_MATCH': {
      leaveCurrentRoom(client);
      if (quickMatchWaiting && quickMatchWaiting !== client && !quickMatchWaiting.closed) {
        const host = quickMatchWaiting;
        quickMatchWaiting = null;
        const code = generateRoomCode();
        rooms.set(code, { host, guest: client });
        host.roomCode = code;
        host.role = 'host';
        client.roomCode = code;
        client.role = 'client';
        sendJson(host, { type: 'MATCH_FOUND', payload: 'HOST:' + code });
        sendJson(client, { type: 'MATCH_FOUND', payload: 'CLIENT:' + code });
        console.log(`[Relay] QuickMatch paired in room ${code}`);
      } else {
        quickMatchWaiting = client;
        sendJson(client, { type: 'QUEUED', payload: 'กำลังค้นหาคู่ต่อสู้ออนไลน์...' });
      }
      break;
    }

    default: {
      // Relay gameplay packet (SYNC_ADMIN, READY, FIRE, SHOT_RESULT, REMATCH) to peer
      if (!client.roomCode) return;
      const room = rooms.get(client.roomCode);
      if (!room) return;
      const peer = room.host === client ? room.guest : room.host;
      if (peer && !peer.closed) {
        sendJson(peer, msg);
      }
      break;
    }
  }
}

function leaveCurrentRoom(client) {
  if (quickMatchWaiting === client) quickMatchWaiting = null;
  if (client.roomCode) {
    const room = rooms.get(client.roomCode);
    if (room) {
      const peer = room.host === client ? room.guest : room.host;
      if (peer && !peer.closed) {
        sendJson(peer, { type: 'PEER_LEFT', payload: 'คู่ต่อสู้ออกจากห้องแล้ว' });
        peer.roomCode = null;
      }
      rooms.delete(client.roomCode);
    }
    client.roomCode = null;
  }
}

const server = http.createServer((req, res) => {
  if (req.url === '/health' || req.url === '/') {
    res.writeHead(200, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify({
      status: 'ok',
      service: 'Battleship Online Relay Server',
      activeRooms: rooms.size,
      waitingQuickMatch: quickMatchWaiting ? 1 : 0
    }));
    return;
  }
  res.writeHead(404);
  res.end('Not Found');
});

server.on('upgrade', (req, socket) => {
  const key = req.headers['sec-websocket-key'];
  if (!key) {
    socket.destroy();
    return;
  }

  const acceptKey = crypto
    .createHash('sha1')
    .update(key + WS_MAGIC_GUID)
    .digest('base64');

  socket.write(
    'HTTP/1.1 101 Switching Protocols\r\n' +
    'Upgrade: websocket\r\n' +
    'Connection: Upgrade\r\n' +
    `Sec-WebSocket-Accept: ${acceptKey}\r\n\r\n`
  );

  const client = { socket, buffer: Buffer.alloc(0), roomCode: null, role: null, closed: false };

  socket.on('data', (chunk) => {
    client.buffer = Buffer.concat([client.buffer, chunk]);
    while (client.buffer.length >= 2) {
      const b0 = client.buffer[0];
      const b1 = client.buffer[1];
      const opcode = b0 & 0x0f;
      const masked = (b1 & 0x80) !== 0;
      let payloadLen = b1 & 0x7f;
      let offset = 2;

      if (payloadLen === 126) {
        if (client.buffer.length < 4) return;
        payloadLen = client.buffer.readUInt16BE(2);
        offset = 4;
      } else if (payloadLen === 127) {
        if (client.buffer.length < 10) return;
        payloadLen = Number(client.buffer.readBigUInt64BE(2));
        offset = 10;
      }

      const maskLen = masked ? 4 : 0;
      const frameLen = offset + maskLen + payloadLen;
      if (client.buffer.length < frameLen) return;

      let payload = client.buffer.subarray(offset + maskLen, frameLen);
      if (masked) {
        const maskKey = client.buffer.subarray(offset, offset + 4);
        const unmasked = Buffer.alloc(payloadLen);
        for (let i = 0; i < payloadLen; i++) {
          unmasked[i] = payload[i] ^ maskKey[i % 4];
        }
        payload = unmasked;
      }

      client.buffer = client.buffer.subarray(frameLen);

      if (opcode === 0x8) {
        // Close frame
        cleanupClient(client);
        socket.end();
        return;
      } else if (opcode === 0x9) {
        // Ping -> Pong
        sendPong(client, payload);
      } else if (opcode === 0x1) {
        // Text frame
        handleMessage(client, payload.toString('utf8'));
      }
    }
  });

  socket.on('close', () => cleanupClient(client));
  socket.on('error', () => cleanupClient(client));
});

server.listen(PORT, '0.0.0.0', () => {
  console.log(`[Battleship Relay] Listening on ws://0.0.0.0:${PORT} (Health: http://localhost:${PORT}/health)`);
});
