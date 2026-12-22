import os
from django.db.models import Avg, Count, Sum
from django.http import JsonResponse
from django.utils import timezone

from .consumers import _QUICK_WAITING, _ROOMS
from .models import PlayerEvent, PlayerSession


def health_view(request):
    return JsonResponse({
        'status': 'ok',
        'service': 'Battleship Django Channels Relay',
        'active_rooms': len(_ROOMS),
        'waiting_quick_match': 1 if _QUICK_WAITING is not None else 0,
        'server_time': timezone.localtime().isoformat(),
    })


def stats_view(request):
    required_key = os.environ.get('ADMIN_STATS_KEY', '')
    if required_key and request.GET.get('key', '') != required_key:
        return JsonResponse({'error': 'Forbidden'}, status=403)

    today = timezone.localdate()
    totals = PlayerSession.objects.aggregate(
        total_sessions=Count('id'),
        unique_ips=Count('ip_address', distinct=True),
        total_shots=Sum('shots_fired'),
        avg_duration_sec=Avg('duration_sec'),
    )
    today_stats = PlayerSession.objects.filter(connected_at__date=today).aggregate(
        today_sessions=Count('id'),
        today_unique_ips=Count('ip_address', distinct=True),
    )
    events = list(
        PlayerEvent.objects.values('event')
        .annotate(count=Count('id'))
        .order_by('-count')
    )
    recent = list(
        PlayerSession.objects.values(
            'session_id', 'ip_address', 'connected_at', 'disconnected_at',
            'duration_sec', 'room_code', 'role', 'shots_fired'
        )[:20]
    )

    return JsonResponse({
        'server_time': timezone.localtime().isoformat(),
        'active_rooms': len(_ROOMS),
        'totals': totals,
        'today': today_stats,
        'event_counts': events,
        'recent_sessions': recent,
    })
