from django.contrib import admin
from .models import PlayerEvent, PlayerSession


@admin.register(PlayerSession)
class PlayerSessionAdmin(admin.ModelAdmin):
    list_display = (
        'ip_address',
        'connected_at',
        'disconnected_at',
        'duration_sec',
        'room_code',
        'role',
        'shots_fired',
        'session_id',
    )
    list_filter = ('role', 'connected_at')
    search_fields = ('ip_address', 'room_code', 'session_id', 'user_agent')
    date_hierarchy = 'connected_at'
    readonly_fields = ('session_id', 'connected_at', 'disconnected_at')


@admin.register(PlayerEvent)
class PlayerEventAdmin(admin.ModelAdmin):
    list_display = (
        'timestamp',
        'ip_address',
        'event',
        'room_code',
        'role',
        'detail',
        'session_id',
    )
    list_filter = ('event', 'role', 'timestamp')
    search_fields = ('ip_address', 'room_code', 'session_id', 'detail')
    date_hierarchy = 'timestamp'
    readonly_fields = ('timestamp',)
