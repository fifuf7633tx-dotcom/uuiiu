# Expects the Unity Linux server build in ./build (the CI workflow copies it there).
FROM ubuntu:22.04
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates libssl3 libicu70 && rm -rf /var/lib/apt/lists/*
RUN useradd -m worm
WORKDIR /server
COPY build/ /server/
RUN chmod +x /server/WormArenaServer.x86_64 && chown -R worm /server
USER worm
ENV PORT=7777 SUPABASE_URL="" SUPABASE_ANON_KEY="" SERVER_SHARED_SECRET="" FUNCTIONS_URL=""
EXPOSE 7777/udp
ENTRYPOINT ["/server/WormArenaServer.x86_64", "-batchmode", "-nographics", "-server", "-logFile", "-"]
