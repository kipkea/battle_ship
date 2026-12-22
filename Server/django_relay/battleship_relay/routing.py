from django.urls import re_path
from .consumers import BattleshipRelayConsumer

websocket_urlpatterns = [
    # Matches both wss://yourdomain.com/ws/battleship and wss://yourdomain.com/ws/battleship/
    re_path(r'^ws/battleship/?$', BattleshipRelayConsumer.as_asgi()),
]
