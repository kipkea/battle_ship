from django.db import models
from django.utils import timezone


class PlayerSession(models.Model):
    session_id = models.CharField(max_length=32, unique=True, db_index=True)
    ip_address = models.GenericIPAddressField(db_index=True)
    connected_at = models.DateTimeField(default=timezone.now, db_index=True)
    disconnected_at = models.DateTimeField(null=True, blank=True)
    duration_sec = models.IntegerField(default=0)
    room_code = models.CharField(max_length=12, blank=True, default='', db_index=True)
    role = models.CharField(max_length=16, blank=True, default='')
    shots_fired = models.IntegerField(default=0)
    user_agent = models.CharField(max_length=160, blank=True, default='')

    class Meta:
        ordering = ['-connected_at']
        verbose_name = 'Player Session'
        verbose_name_plural = 'Player Sessions'

    def __str__(self):
        return f'{self.ip_address} ({self.room_code or "no-room"}) @ {self.connected_at:%Y-%m-%d %H:%M:%S}'


class PlayerEvent(models.Model):
    timestamp = models.DateTimeField(default=timezone.now, db_index=True)
    ip_address = models.GenericIPAddressField(db_index=True)
    session_id = models.CharField(max_length=32, db_index=True)
    event = models.CharField(max_length=32, db_index=True)
    room_code = models.CharField(max_length=12, blank=True, default='')
    role = models.CharField(max_length=16, blank=True, default='')
    detail = models.CharField(max_length=255, blank=True, default='')
    user_agent = models.CharField(max_length=160, blank=True, default='')

    class Meta:
        ordering = ['-timestamp']
        verbose_name = 'Player Event'
        verbose_name_plural = 'Player Events'

    def __str__(self):
        return f'[{self.timestamp:%Y-%m-%d %H:%M:%S}] {self.ip_address} {self.event}'
