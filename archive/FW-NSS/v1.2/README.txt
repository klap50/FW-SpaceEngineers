FW NSS v1.2 - experimental / Space Engineers 1
Install folder into IngameScripts/local. Same names as v1.1.
Starts MONITOR. STOP PAM before testing. ARM enables emergency stop, not continuous speed control. CRUISE (50 m/s), APPROACH (10 m/s) are stop thresholds. DOCKING disables automatic intervention; manual supervision required. Drills active bypass automatic protection. RESET at rest releases HOLD; manually enable PAM and CONT. CALRESET clears conservative learned factor; REFRESH rescans. Optional Navigation!LCD!.
Camera scans are single rays, not full volume; lateral movement and insufficient scan cause HOLD at >=3 m/s in ARMED except docking/drilling/connectable. No dynamic docking or automatic resumption. Calibration uses speed loss in zero gravity during automatic HOLD; only reduces estimated acceleration, session only. No guarantee against collision. Telemetry speed is advisory.
Not compiled in game. Preserve v1.1. Test empty, then loaded, in open space at low speed.
