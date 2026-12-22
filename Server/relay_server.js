/**
 * Battleship Online WebSocket Relay Server (Unix Domain Socket + SQLite Analytics)
 * Zero external npm dependencies on Node.js 22.5+ (uses built-in node:sqlite).
 *
 * Production (AWS Debian + Nginx + Django):
 *   SOCKET_PATH=/run/battleship-relay/battleship.sock
 *   DB_PATH=/opt/battle_ship/Server/data/battleship_analytics.db
 *
 * Local Windows Dev (no SOCKET_PATH):
 *   PORT=8765 (fallback)
 *
 * Env vars:
 *   SOCKET_PATH      Unix domain socket path (default on Linux: /run/battleship-relay/battleship.sock)
 *   PORT             TCP port fallback (used only if SOCKET_PATH is empty)
 *   DB_PATH          SQLite database file path (default: ./data/battleship_analytics.db)
 *   LOG_TZ           Local timezone for timestamps (default: Asia/Bangkok)
 *   ADMIN_STATS_KEY  Optional secret key to enable GET /stats?key=...
 */

const http = require('http');
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');

const IS_LINUX = process.platform === 'linux';
const SOCKET_PATH = process.env.SOCKET_PATH !== undefined
  ? process.env.SOCKET_PATH.trim()
  : (IS_LINUX ? '/run/battleship-relay/battleship.sock' : '');
const PORT = parseInt(process.env.PORT || '8765', 10);
const DB_PATH = process.env.DB_PATH || path.join(__dirname, 'data', 'battleship_analytics.db');
const LOG_TZ = process.env.LOG_TZ || 'Asia/Bangkok';
const ADMIN_STATS_KEY = process.env.ADMIN_STATS_KEY || '';
const WS_MAGIC_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';

// --- SQLite Initialization (built-in node:sqlite on Node 22.5+, fallback better-sqlite3) ---
function openDatabase(dbFilePath) {
  fs.mkdirSync(path.dirname(dbFilePath), { recursive: true });

  let db;
  try {
    const { DatabaseSync } = require('node:sqlite');
    db = new DatabaseSync(dbFilePath);
  } catch (err) {
    try {
      const BetterSqlite3 = require('better-sqlite3');
      db = new BetterSqlite3(dbFilePath);
    } catch (_) {
      console.error('[SQLite] Requires Node.js >= 22.5 (built-in node:sqlite) or "better-sqlite3" package.');
      throw err;
    }
  }

  // Enable WAL mode so Django/Python analytics scripts can read concurrently without locking
  db.exec(`
    PRAGMA journal_mode = WAL;
    PRAGMA synchronous = NORMAL;

    CREATE TABLE IF NOT EXISTS player_sessions (
      session_id TEXT PRIMARY KEY,
      ip TEXT NOT NULL,
      connected_at_utc TEXT NOT NULL,
      connected_at_local TEXT NOT NULL,
      disconnected_at_utc TEXT,
      disconnected_at_local TEXT,
      duration_sec INTEGER DEFAULT 0,
      room_code TEXT DEFAULT '',
      role TEXT DEFAULT '',
      shots_fired INTEGER DEFAULT 0,
      user_agent TEXT DEFAULT ''
    );
    CREATE INDEX IF NOT EXISTS idx_sessions_ip ON player_sessions(ip);
    CREATE INDEX IF NOT EXISTS idx_sessions_time ON player_sessions(connected_at_local);

    CREATE TABLE IF NOT EXISTS player_events (
      id INTEGER PRIMARY KEY AUTOINCREMENT,
      timestamp_utc TEXT NOT NULL,
      timestamp_local TEXT NOT NULL,
      ip TEXT NOT NULL,
      session_id TEXT NOT NULL,
      event TEXT NOT NULL,
      room_code TEXT DEFAULT '',
      role TEXT DEFAULT '',
      detail TEXT DEFAULT '',
      user_agent TEXT DEFAULT ''
    );
    CREATE INDEX IF NOT EXISTS idx_events_ip ON player_events(ip);
    CREATE INDEX IF NOT EXISTS idx_events_time ON player_events(timestamp_local);
    CREATE INDEX IF NOT EXISTS idx_events_type ON player_events(event);
  `);

  return db;
}

const db = openDatabase(DB_PATH);

const stmtInsertSession = db.prepare(`
  INSERT INTO player_sessions (session_id, ip, connected_at_utc, connected_at_local, user_agent)
  VALUES (?, ?, ?, ?, ?)
`);

const stmtUpdateSessionRoom = db.prepare(`
  UPDATE player_sessions SET room_code = ?, role = ? WHERE session_id = ?
`);

const stmtIncrementShots = db.prepare(`
  UPDATE player_sessions SET shots_fired = shots_fired + 1 WHERE session_id = ?
`);

const stmtCloseSession = db.prepare(`
  UPDATE player_sessions
  SET disconnected_at_utc = ?, disconnected_at_local = ?, duration_sec = ?, room_code = ?, role = ?
  WHERE session_id = ?
`);

const stmtInsertEvent = db.prepare(`
  INSERT INTO player_events (timestamp_utc, timestamp_local, ip, session_id, event, room_code, role, detail, user_agent)
  VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)
`);

const rooms = new Map(); // code -> { host: client, guest: client }
let quickMatchWaiting = null;

// --- Time & IP Helpers ---
function formatLocalTimestamp(date) {
  try {
    return new Intl.DateTimeFormat('sv-SE', {
      timeZone: LOG_TZ,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      hour: '2-digit',
      minute: '2-digit',
      second: '2-digit',
      hour12: false
    }).format(date).replace(' ', 'T');
  } catch (_) {
    return date.toISOString();
  }
}

function extractClientIp(req) {
  const xff = req.headers['x-forwarded-for'];
  let ip = '';
  if (typeof xff === 'string' && xff.trim().length > 0) {
    ip = xff.split(',')[0].trim();
  } else if (typeof req.headers['x-real-ip'] === 'string' && req.headers['x-real-ip'].trim().length > 0) {
    ip = req.headers['x-real-ip'].trim();
  } else {
    ip = (req.socket && req.socket.remoteAddress) ? req.socket.remoteAddress : 'unknown';
  }
  if (ip.startsWith('::ffff:')) {
    ip = ip.slice(7);
  }
  return ip;
}

function logEvent(eventType, client, detail = '') {
  try {
    const now = new Date();
    stmtInsertEvent.run(
      now.toISOString(),
      formatLocalTimestamp(now),
      client ? client.ip : 'server',
      client ? client.sessionId : '',
      eventType,
      client && client.roomCode ? client.roomCode : '',
      client && client.role ? client.role : '',
      detail || '',
      client && client.userAgent ? client.userAgent : ''
    );
  } catch (err) {
    console.error('[SQLite] logEvent error:', err.message);
  }
}

function queryAnalyticsSummary() {
  const todayPrefix = formatLocalTimestamp(new Date()).slice(0, 10) + '%';

  const totals = db.prepare(`
    SELECT
      COUNT(*) AS total_sessions,
      COUNT(DISTINCT ip) AS unique_ips,
      COALESCE(SUM(shots_fired), 0) AS total_shots,
      COALESCE(AVG(duration_sec), 0) AS avg_duration_sec
    FROM player_sessions
  `).get();

  const today = db.prepare(`
    SELECT
      COUNT(*) AS today_sessions,
      COUNT(DISTINCT ip) AS today_unique_ips
    FROM player_sessions
    WHERE connected_at_local LIKE ?
  `).get(todayPrefix);

  const eventRows = db.prepare(`
    SELECT event, COUNT(*) AS count
    FROM player_events
    GROUP BY event
    ORDER BY count DESC
  `).all();

  const recentSessions = db.prepare(`
    SELECT session_id, ip, connected_at_local, disconnected_at_local, duration_sec, room_code, role, shots_fired
    FROM player_sessions
    ORDER BY connected_at_utc DESC
    LIMIT 20
  `).all();

  return {
    serverTimeLocal: formatLocalTimestamp(new Date()),
    timezone: LOG_TZ,
    dbPath: DB_PATH,
    activeRooms: rooms.size,
    waitingQuickMatch: quickMatchWaiting ? 1 : 0,
    totals,
    today,
    eventCounts: eventRows,
    recentSessions
  };
}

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
    header[0] = 0x81;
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
  header[0] = 0x8A;
  header[1] = len;
  try {
    client.socket.write(len > 0 ? Buffer.concat([header, payload]) : header);
  } catch (_) {}
}

function cleanupClient(client) {
  if (client.closed) return;
  client.closed = true;

  const now = new Date();
  const durationSec = Math.round((now.getTime() - client.connectedAtMs) / 1000);
  try {
    stmtCloseSession.run(
      now.toISOString(),
      formatLocalTimestamp(now),
      durationSec,
      client.roomCode || '',
      client.role || '',
      client.sessionId
    );
  } catch (_) {}
  logEvent('DISCONNECT', client, `duration_sec=${durationSec}`);

  if (quickMatchWaiting === client) {
    quickMatchWaiting = null;
  }

  if (client.roomCode) {
    const room = rooms.get(client.roomCode);
    if (room) {
      const peer = room.host === client ? room.guest : room.host;
      if (peer && !peer.closed) {
        sendJson(peer, { type: 'PEER_LEFT', payload: 'คู่ต่อสู้ออกจากห้องแล้ว' });
        logEvent('PEER_LEFT', peer, `left_by=${client.sessionId}`);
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
      try { stmtUpdateSessionRoom.run(code, 'host', client.sessionId); } catch (_) {}
      sendJson(client, { type: 'ROOM_CREATED', payload: code });
      logEvent('CREATE_ROOM', client, `room=${code}`);
      console.log(`[Relay] ${client.ip} created room ${code}`);
      break;
    }

    case 'JOIN_ROOM': {
      leaveCurrentRoom(client);
      const code = String(msg.payload || '').trim().toUpperCase();
      const room = rooms.get(code);
      if (!room) {
        sendJson(client, { type: 'ERROR', payload: `ไม่พบห้องรหัส "${code}"` });
        logEvent('JOIN_FAILED', client, `not_found=${code}`);
        return;
      }
      if (room.guest) {
        sendJson(client, { type: 'ERROR', payload: `ห้อง "${code}" เต็มแล้ว` });
        logEvent('JOIN_FAILED', client, `room_full=${code}`);
        return;
      }
      room.guest = client;
      client.roomCode = code;
      client.role = 'client';
      try { stmtUpdateSessionRoom.run(code, 'client', client.sessionId); } catch (_) {}
      sendJson(room.host, { type: 'MATCH_FOUND', payload: 'HOST:' + code });
      sendJson(room.guest, { type: 'MATCH_FOUND', payload: 'CLIENT:' + code });
      logEvent('MATCH_FOUND', room.host, `mode=room peer_ip=${client.ip}`);
      logEvent('MATCH_FOUND', room.guest, `mode=room peer_ip=${room.host.ip}`);
      console.log(`[Relay] Room ${code} matched (${room.host.ip} vs ${client.ip})`);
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
        try {
          stmtUpdateSessionRoom.run(code, 'host', host.sessionId);
          stmtUpdateSessionRoom.run(code, 'client', client.sessionId);
        } catch (_) {}
        sendJson(host, { type: 'MATCH_FOUND', payload: 'HOST:' + code });
        sendJson(client, { type: 'MATCH_FOUND', payload: 'CLIENT:' + code });
        logEvent('MATCH_FOUND', host, `mode=quick_match peer_ip=${client.ip}`);
        logEvent('MATCH_FOUND', client, `mode=quick_match peer_ip=${host.ip}`);
        console.log(`[Relay] QuickMatch paired in room ${code} (${host.ip} vs ${client.ip})`);
      } else {
        quickMatchWaiting = client;
        sendJson(client, { type: 'QUEUED', payload: 'กำลังค้นหาคู่ต่อสู้ออนไลน์...' });
        logEvent('QUICK_MATCH_QUEUED', client);
      }
      break;
    }

    default: {
      if (!client.roomCode) return;
      const room = rooms.get(client.roomCode);
      if (!room) return;
      const peer = room.host === client ? room.guest : room.host;
      if (peer && !peer.closed) {
        sendJson(peer, msg);
        if (msg.type === 'FIRE') {
          try { stmtIncrementShots.run(client.sessionId); } catch (_) {}
          logEvent('FIRE', client, `coord=${msg.x},${msg.y}`);
        } else if (msg.type === 'SHOT_RESULT' && msg.outcome === 5) {
          logEvent('GAME_FINISHED', client, `winner_peer=${peer.ip}`);
        } else if (msg.type === 'REMATCH') {
          logEvent('REMATCH', client);
        }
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
  const urlObj = new URL(req.url, 'http://localhost');

  if (urlObj.pathname === '/health' || urlObj.pathname === '/') {
    res.writeHead(200, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify({
      status: 'ok',
      service: 'Battleship Online Relay Server',
      transport: SOCKET_PATH ? 'unix-socket' : 'tcp-port',
      activeRooms: rooms.size,
      waitingQuickMatch: quickMatchWaiting ? 1 : 0,
      serverTimeLocal: formatLocalTimestamp(new Date())
    }));
    return;
  }

  if (urlObj.pathname === '/stats' && ADMIN_STATS_KEY) {
    const key = urlObj.searchParams.get('key') || '';
    if (key !== ADMIN_STATS_KEY) {
      res.writeHead(403, { 'Content-Type': 'application/json' });
      res.end(JSON.stringify({ error: 'Forbidden' }));
      return;
    }
    res.writeHead(200, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify(queryAnalyticsSummary(), null, 2));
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

  const now = new Date();
  const clientIp = extractClientIp(req);
  const sessionId = crypto.randomBytes(6).toString('hex');
  const userAgent = String(req.headers['user-agent'] || '').slice(0, 120);

  const client = {
    socket,
    buffer: Buffer.alloc(0),
    ip: clientIp,
    sessionId,
    userAgent,
    connectedAtMs: now.getTime(),
    roomCode: null,
    role: null,
    closed: false
  };

  try {
    stmtInsertSession.run(sessionId, clientIp, now.toISOString(), formatLocalTimestamp(now), userAgent);
  } catch (err) {
    console.error('[SQLite] insertSession error:', err.message);
  }
  logEvent('CONNECT', client);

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
        cleanupClient(client);
        socket.end();
        return;
      } else if (opcode === 0x9) {
        sendPong(client, payload);
      } else if (opcode === 0x1) {
        handleMessage(client, payload.toString('utf8'));
      }
    }
  });

  socket.on('close', () => cleanupClient(client));
  socket.on('error', () => cleanupClient(client));
});

function startListening() {
  if (SOCKET_PATH) {
    const sockDir = path.dirname(SOCKET_PATH);
    fs.mkdirSync(sockDir, { recursive: true });
    if (fs.existsSync(SOCKET_PATH)) {
      try { fs.unlinkSync(SOCKET_PATH); } catch (_) {}
    }
    server.listen(SOCKET_PATH, () => {
      try { fs.chmodSync(SOCKET_PATH, 0o660); } catch (_) {}
      console.log(`[Battleship Relay] Listening on Unix Socket: ${SOCKET_PATH}`);
      console.log(`[Battleship Relay] SQLite Analytics DB: ${DB_PATH}`);
    });
  } else {
    server.listen(PORT, '0.0.0.0', () => {
      console.log(`[Battleship Relay] Listening on ws://0.0.0.0:${PORT}`);
      console.log(`[Battleship Relay] SQLite Analytics DB: ${DB_PATH}`);
    });
  }
}

function shutdown() {
  try { server.close(); } catch (_) {}
  if (SOCKET_PATH && fs.existsSync(SOCKET_PATH)) {
    try { fs.unlinkSync(SOCKET_PATH); } catch (_) {}
  }
  try { db.close(); } catch (_) {}
  process.exit(0);
}

process.on('SIGINT', shutdown);
process.on('SIGTERM', shutdown);

startListening();
