FW-NSS v1.8 — Precision Docking (experimental)
Based on v1.7. DDS v0.1 unchanged. No Connect() called.
Install on miner CPU-FWNavigation. Keep PAM OFF, drills OFF, stationary Rorqual, space only.
Sensors front/back: Front 10m, Back 1m, Left/Right/Top/Bottom >=5m; detect asteroid, large/small ships, stations, friendly/neutral/enemy. Verify coverage of actual hull.
Start stationary, connector facing port within 60 degrees, axial 19–100m, lateral <=10m. Clear corridor, no other ships. Test first with small offsets and empty cargo.
DOCK20 or ALIGN: start same positioning routine. READY MANUAL: holds position until RELEASE; then take remote control and reverse slowly. ABORT: cancels, zeroes overrides, enables dampeners. BRAKE: cancels and enters emergency lock.
Targets 0.1m position, ~0.26deg per axis, 0.02m/s, 5s stable. Axial speed <=0.8m/s, lateral <=0.25m/s. 240s overall timeout including hold.
Static mothership only, no collision-free route planner, no port availability in DDS packet, no guaranteed swept-volume coverage. Sensor contacts abort even if friendly. On script failure manually clear overrides and enable dampeners. Not compiled in game.
