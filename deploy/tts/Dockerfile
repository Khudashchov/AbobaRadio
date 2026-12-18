# Host voice (D-028): Piper HTTP server with a Ukrainian voice baked into the image.
# piper-tts ships wheels for amd64 and arm64 (Oracle Ampere).
FROM python:3.12-slim

ARG PIPER_VERSION=1.9.2
ARG PIPER_VOICE=uk_UA-ukrainian_tts-medium

RUN pip install --no-cache-dir "piper-tts[http]==${PIPER_VERSION}" \
    && useradd --system --home-dir /voices piper \
    && mkdir -p /voices \
    && python -m piper_tts.download_voices --data-dir /voices "${PIPER_VOICE}" \
    && chown -R piper /voices

ENV PIPER_VOICE=${PIPER_VOICE}
USER piper
WORKDIR /voices
EXPOSE 5000

# The bot picks the speaker per request (Tts__Speaker).
CMD ["sh", "-c", "exec python -m piper_tts.http_server --host 0.0.0.0 --port 5000 --data-dir /voices -m \"/voices/${PIPER_VOICE}.onnx\""]
