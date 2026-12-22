from django.contrib import admin
from django.urls import path
from battleship_relay.views import health_view, stats_view

urlpatterns = [
    path('admin/', admin.site.urls),
    path('ws/battleship/health/', health_view, name='battleship_health'),
    path('ws/battleship/stats/', stats_view, name='battleship_stats'),
    path('health/', health_view, name='health'),
]
