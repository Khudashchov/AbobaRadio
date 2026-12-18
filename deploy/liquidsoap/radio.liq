# AbobaRadio playout (D-012, D-013, D-031).
# The bot decides what plays: Liquidsoap asks it for the next item and reports when an item
# starts. Intros "before the track" come as separate items; intros "over the start" ride on
# the track and are mixed in with the music ducked. If the bot is down, the base library plays
# straight from disk; silence only when even that is empty.

settings.log.stdout := true
settings.log.file := false

icecast_host = environment.get(default="icecast", "ICECAST_HOST")
icecast_port = int_of_string(environment.get(default="8000", "ICECAST_PORT"))
icecast_password = environment.get("ICECAST_SOURCE_PASSWORD")
icecast_mount = environment.get(default="stream", "ICECAST_MOUNT")
bot_url = environment.get(default="http://bot:8080", "BOT_URL")
control_port = int_of_string(environment.get(default="8080", "CONTROL_PORT"))

# Next item from the bot: an annotated request, or nothing (204 / bot unreachable).
def next_item() =
  try
    response = http.get(timeout=3., "#{bot_url}/internal/playout/next")
    if response.status_code == 200 and response != "" then
      request.create(response)
    else
      null
    end
  catch err do
    log.important(label="playout", "Bot unreachable: #{err.message}")
    null
  end
end

music = request.dynamic(id="music", retry_delay=5., next_item)

# Intros over the start of a track, mixed on top of the music.
voice = request.queue(id="voice")

# Tells the bot an item went on air; the bot answers "skip" when that play was skipped meanwhile.
def report_started(play_id) =
  try
    answer = http.post(timeout=3., "#{bot_url}/internal/playout/started?play=#{play_id}")
    if answer == "skip" then
      music.skip()
      voice.skip()
    end
  catch err do
    log.important(label="playout", "Could not report play #{play_id}: #{err.message}")
  end
end

music.on_track(synchronous=true, fun (m) -> begin
  if m["over_intro"] != "" then
    voice.push(request.create(m["over_intro"]))
  end
  play_id = m["play_id"]
  if play_id != "" then
    thread.run(fast=false, fun () -> report_started(play_id))
  end
end)

# Fallback when the bot is down; switches back as soon as the bot answers again.
base = playlist(mode="randomize", reload_mode="watch", "/media/base")
radio = fallback(track_sensitive=false, [music, base])
radio = smooth_add(normal=radio, special=voice)
radio = mksafe(radio)

# Control for the bot inside compose (not exposed by Caddy): POST /skip.
harbor.http.register(port=control_port, method="POST", "/skip", fun (_, response) -> begin
  music.skip()
  voice.skip()
  response.data("ok")
end)

output.icecast(
  %mp3(bitrate = 128),
  host = icecast_host,
  port = icecast_port,
  password = icecast_password,
  mount = icecast_mount,
  name = "AbobaRadio",
  description = "Радіо для своїх",
  public = false,
  encoding = "UTF-8",
  radio
)
