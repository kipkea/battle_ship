from django.db import migrations, models
import django.utils.timezone


class Migration(migrations.Migration):

    initial = True

    dependencies = []

    operations = [
        migrations.CreateModel(
            name='PlayerSession',
            fields=[
                ('id', models.BigAutoField(auto_created=True, primary_key=True, serialize=False, verbose_name='ID')),
                ('session_id', models.CharField(db_index=True, max_length=32, unique=True)),
                ('ip_address', models.GenericIPAddressField(db_index=True)),
                ('connected_at', models.DateTimeField(db_index=True, default=django.utils.timezone.now)),
                ('disconnected_at', models.DateTimeField(blank=True, null=True)),
                ('duration_sec', models.IntegerField(default=0)),
                ('room_code', models.CharField(blank=True, db_index=True, default='', max_length=12)),
                ('role', models.CharField(blank=True, default='', max_length=16)),
                ('shots_fired', models.IntegerField(default=0)),
                ('user_agent', models.CharField(blank=True, default='', max_length=160)),
            ],
            options={
                'verbose_name': 'Player Session',
                'verbose_name_plural': 'Player Sessions',
                'ordering': ['-connected_at'],
            },
        ),
        migrations.CreateModel(
            name='PlayerEvent',
            fields=[
                ('id', models.BigAutoField(auto_created=True, primary_key=True, serialize=False, verbose_name='ID')),
                ('timestamp', models.DateTimeField(db_index=True, default=django.utils.timezone.now)),
                ('ip_address', models.GenericIPAddressField(db_index=True)),
                ('session_id', models.CharField(db_index=True, max_length=32)),
                ('event', models.CharField(db_index=True, max_length=32)),
                ('room_code', models.CharField(blank=True, default='', max_length=12)),
                ('role', models.CharField(blank=True, default='', max_length=16)),
                ('detail', models.CharField(blank=True, default='', max_length=255)),
                ('user_agent', models.CharField(blank=True, default='', max_length=160)),
            ],
            options={
                'verbose_name': 'Player Event',
                'verbose_name_plural': 'Player Events',
                'ordering': ['-timestamp'],
            },
        ),
    ]
