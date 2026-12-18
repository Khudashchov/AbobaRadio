# Icecast with listener authentication through the bot (D-015, D-031).
# The image's entrypoint writes passwords and the hostname from the environment; ours also puts
# the source password into the /stream mount, which has its own authentication.
FROM libretime/icecast:2.5.0
COPY --chown=icecast icecast.xml /etc/icecast.xml
COPY entrypoint.sh /usr/local/bin/abobaradio-entrypoint
ENTRYPOINT ["abobaradio-entrypoint"]
CMD ["icecast", "-c", "/etc/icecast.xml"]
