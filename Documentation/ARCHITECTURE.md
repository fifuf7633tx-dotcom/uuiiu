# Code map
- `Core/` config, bootstrap, settings, audio, skin catalog · `Worm/WormBody` shared segment maths
- `Network/GameSimulation` pure authoritative sim (unit-tested) · `GameRoom` phases/rosters/snapshots · `ServerHost` NetworkManager, approval, routing · `ClientConnection` client + reconnect · `BackendClient` server->Supabase
- `Arena/` WorldView (prediction, culling, camera, FX), WormView · `Player/LocalInput` joystick/boost
- `Supabase/` REST auth + function caller · `Matchmaking/` · `Shop/` · `UI/` runtime uGUI (GameApp flow, screens, HUD)
- Wire format: see `Network/NetMessages.cs` and `GameRoom.FlushNetwork`.
