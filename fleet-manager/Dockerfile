FROM ubuntu:22.04

ENV DEBIAN_FRONTEND=noninteractive

RUN apt-get update \
    && apt-get install -y --no-install-recommends \
       ca-certificates \
       libatomic1 \
       libcurl4 \
       libgcc-s1 \
       libstdc++6 \
       libunwind8 \
       zlib1g \
    && rm -rf /var/lib/apt/lists/*

ARG SERVER_EXECUTABLE=ARSTRIKE_Server.x86_64
COPY Build/LinuxServer/ /opt/arstrike/server/
COPY fleet-manager/start-server.sh /usr/local/bin/arstrike-start-server

RUN case "$SERVER_EXECUTABLE" in \
      ""|*/*|*..*) echo "SERVER_EXECUTABLE must be a filename inside Build/LinuxServer." >&2; exit 1 ;; \
    esac \
    && test -f "/opt/arstrike/server/$SERVER_EXECUTABLE" \
    && chmod +x "/opt/arstrike/server/$SERVER_EXECUTABLE" \
    && chmod +x /usr/local/bin/arstrike-start-server

ENV UNITY_SERVER_EXECUTABLE=/opt/arstrike/server/ARSTRIKE_Server.x86_64

WORKDIR /opt/arstrike/server
EXPOSE 7777/udp
ENTRYPOINT ["/usr/local/bin/arstrike-start-server"]
