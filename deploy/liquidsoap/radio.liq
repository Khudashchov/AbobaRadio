# AbobaRadio playout (D-012, D-013).
# Stage 2: plays the base library from /media/base in shuffle, silence if it is empty.
# Stage 5: the next item comes from the bot's internal API instead.

settings.log.stdout := true
settings.log.file := false

icecast_host = environment.get(default="icecast", "ICECAST_HOST")
icecast_port = int_of_string(environment.get(default="8000", "ICECAST_PORT"))
icecast_password = environment.get("ICECAST_SOURCE_PASSWORD")
icecast_mount = environment.get(default="stream", "ICECAST_MOUNT")

base = playlist(mode="randomize", reload_mode="watch", "/media/base")
radio = mksafe(base)

output.icecast(
  %mp3(bitrate = 128),
  host = icecast_host,
  port = icecast_port,
  password = icecast_password,
  mount = icecast_mount,
  name = "AbobaRadio",
  description = "Радіо для своїх",
  public = false,
  radio
)
