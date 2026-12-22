import json
import random
import secrets
from channels.db import database_sync_to_async
from channels.generic.websocket import AsyncWebsocketConsumer
from django.db.models import F
from django.utils import timezone

from .models import PlayerEvent, PlayerSession

ROOM_CHARS = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'

# In-memory matchmaking state (single Daphne worker process)
_ROOMS = {}          # room_code -> {'host': consumer, 'guest': consumer | None}
_QUICK_WAITING = None


def _generate_room_code() -> str:
    while True:
        code = ''.join(random.choice(ROOM_CHARS) for _ in range(6))
        if code not in _ROOMS:
            return code


def _extract_client_ip(scope) -> str:
    headers = {k.decode('latin1').lower(): v.decode('latin1') for k, v in scope.get('headers', [])}
    xff = headers.get('x-forwarded-for', '').strip()
    if xff:
        ip = xff.split(',')[0].strip()
    else:
        ip = headers.get('x-real-ip', '').strip()
        if not ip:
            client = scope.get('client')
            ip = client[0] if client and client[0] else '127.0.0.1'
    if ip.startswith('::ffff:'):
        ip = ip[7:]
    return ip


def _extract_user_agent(scope) -> str:
    for k, v in scope.get('headers', []):
        if k.decode('latin1').lower() == 'user-agent':
            return v.decode('latin1', errors='ignore')[:160]
    return ''


class BattleshipRelayConsumer(AsyncWebsocketConsumer):
    async def connect(self):
        self.session_id = secrets.token_hex(6)
        self.ip_address = _extract_client_ip(self.scope)
        self.user_agent = _extract_user_agent(self.scope)
        self.connected_at = timezone.now()
        self.room_code = ''
        self.role = ''

        await self.accept()
        await self._db_create_session()
        await self._db_log_event('CONNECT')

    async def disconnect(self, close_code):
        global _QUICK_WAITING

        duration_sec = max(0, int((timezone.now() - self.connected_at).total_seconds()))
        await self._db_close_session(duration_sec)
        await self._db_log_event('DISCONNECT', f'duration_sec={duration_sec}')

        if _QUICK_WAITING is self:
            _QUICK_WAITING = None

        await self._leave_current_room(notify_peer=True)

    async def receive(self, text_data=None, bytes_data=None):
        if not text_data:
            return
        try:
            msg = json.loads(text_data)
        except Exception:
            return

        msg_type = msg.get('type')
        if not msg_type:
            return

        if msg_type == 'CREATE_ROOM':
            await self._handle_create_room()
        elif msg_type == 'JOIN_ROOM':
            code = str(msg.get('payload', '')).strip().upper()
            await self._handle_join_room(code)
        elif msg_type == 'QUICK_MATCH':
            await self._handle_quick_match()
        else:
            await self._relay_to_peer(msg)

    async def _send_json(self, payload: dict):
        try:
            await self.send(text_data=json.dumps(payload, ensure_ascii=False))
        except Exception:
            pass

    async def _handle_create_room(self):
        await self._leave_current_room(notify_peer=True)
        code = _generate_room_code()
        _ROOMS[code] = {'host': self, 'guest': None}
        self.room_code = code
        self.role = 'host'

        await self._db_update_session_room(code, 'host')
        await self._db_log_event('CREATE_ROOM', f'room={code}')
        await self._send_json({'type': 'ROOM_CREATED', 'payload': code})

    async def _handle_join_room(self, code: str):
        await self._leave_current_room(notify_peer=True)
        room = _ROOMS.get(code)
        if not room:
            await self._db_log_event('JOIN_FAILED', f'not_found={code}')
            await self._send_json({'type': 'ERROR', 'payload': f'ไม่พบห้องรหัส "{code}"'})
            return
        if room['guest'] is not None:
            await self._db_log_event('JOIN_FAILED', f'room_full={code}')
            await self._send_json({'type': 'ERROR', 'payload': f'ห้อง "{code}" เต็มแล้ว'})
            return

        room['guest'] = self
        self.room_code = code
        self.role = 'client'
        host = room['host']

        await self._db_update_session_room(code, 'client')
        await host._db_log_event('MATCH_FOUND', f'mode=room peer_ip={self.ip_address}')
        await self._db_log_event('MATCH_FOUND', f'mode=room peer_ip={host.ip_address}')

        await host._send_json({'type': 'MATCH_FOUND', 'payload': f'HOST:{code}'})
        await self._send_json({'type': 'MATCH_FOUND', 'payload': f'CLIENT:{code}'})

    async def _handle_quick_match(self):
        global _QUICK_WAITING
        await self._leave_current_room(notify_peer=True)

        if _QUICK_WAITING is not None and _QUICK_WAITING is not self:
            host = _QUICK_WAITING
            _QUICK_WAITING = None
            code = _generate_room_code()
            _ROOMS[code] = {'host': host, 'guest': self}
            host.room_code = code
            host.role = 'host'
            self.room_code = code
            self.role = 'client'

            await host._db_update_session_room(code, 'host')
            await self._db_update_session_room(code, 'client')
            await host._db_log_event('MATCH_FOUND', f'mode=quick_match peer_ip={self.ip_address}')
            await self._db_log_event('MATCH_FOUND', f'mode=quick_match peer_ip={host.ip_address}')

            await host._send_json({'type': 'MATCH_FOUND', 'payload': f'HOST:{code}'})
            await self._send_json({'type': 'MATCH_FOUND', 'payload': f'CLIENT:{code}'})
        else:
            _QUICK_WAITING = self
            await self._db_log_event('QUICK_MATCH_QUEUED')
            await self._send_json({'type': 'QUEUED', 'payload': 'กำลังค้นหาคู่ต่อสู้ออนไลน์...'})

    async def _relay_to_peer(self, msg: dict):
        if not self.room_code:
            return
        room = _ROOMS.get(self.room_code)
        if not room:
            return
        peer = room['guest'] if room['host'] is self else room['host']
        if peer is None:
            return

        await peer._send_json(msg)

        msg_type = msg.get('type')
        if msg_type == 'FIRE':
            await self._db_increment_shots()
            await self._db_log_event('FIRE', f"coord={msg.get('x')},{msg.get('y')}")
        elif msg_type == 'SHOT_RESULT' and msg.get('outcome') == 5:
            await self._db_log_event('GAME_FINISHED', f'winner_peer={peer.ip_address}')
        elif msg_type == 'REMATCH':
            await self._db_log_event('REMATCH')

    async def _leave_current_room(self, notify_peer: bool):
        global _QUICK_WAITING
        if _QUICK_WAITING is self:
            _QUICK_WAITING = None

        if not self.room_code:
            return
        room = _ROOMS.pop(self.room_code, None)
        self.room_code = ''
        if not room:
            return

        peer = room['guest'] if room['host'] is self else room['host']
        if peer is not None:
            peer.room_code = ''
            if notify_peer:
                await peer._db_log_event('PEER_LEFT', f'left_by={self.session_id}')
                await peer._send_json({'type': 'PEER_LEFT', 'payload': 'คู่ต่อสู้ออกจากห้องแล้ว'})

    # --- Async-safe SQLite ORM helpers ---
    @database_sync_to_async
    def _db_create_session(self):
        PlayerSession.objects.create(
            session_id=self.session_id,
            ip_address=self.ip_address,
            connected_at=self.connected_at,
            user_agent=self.user_agent,
        )

    @database_sync_to_async
    def _db_update_session_room(self, code: str, role: str):
        PlayerSession.objects.filter(session_id=self.session_id).update(
            room_code=code, role=role
        )

    @database_sync_to_async
    def _db_increment_shots(self):
        PlayerSession.objects.filter(session_id=self.session_id).update(
            shots_fired=F('shots_fired') + 1
        )

    @database_sync_to_async
    def _db_close_session(self, duration_sec: int):
        PlayerSession.objects.filter(session_id=self.session_id).update(
            disconnected_at=timezone.now(),
            duration_sec=duration_sec,
            room_code=self.room_code,
            role=self.role,
        )

    @database_sync_to_async
    def _db_log_event(self, event: str, detail: str = ''):
        PlayerEvent.objects.create(
            ip_address=self.ip_address,
            session_id=self.session_id,
            event=event,
            room_code=self.room_code,
            role=self.role,
            detail=detail[:255],
            user_agent=self.user_agent,
        )
