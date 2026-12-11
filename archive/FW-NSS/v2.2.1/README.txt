FW-NSS v2.2.1 — experimental control ownership / SAFE
Based on v2.2.0. DDS v0.2 unchanged.
SAFE: STOP PAM, disable PAM and PAMDOCK, clear thrust and gyro overrides, restore saved thruster and sensor settings, disable drills and autopilot, enable dampeners. Verify actual stop and enabled thrusters manually.
HOLD: restore saved thruster states and enable dampeners at <=0.2 m/s. RESET leaves dampeners on.
OWNER and GYRO WATCH: diagnostic only, no automatic gyro recovery.
PAM re-enabled during NSS docking: stop PAM and abort.
Manual DOCK: PAM OFF, clear corridor, DDS LIVE, initial geometry accepted.
Test MONITOR with PAMDOCK OFF before re-enabling GUARD and PAMDOCK ON.
No in-game compilation or integration QA performed.
