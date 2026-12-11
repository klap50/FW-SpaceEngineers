FW-NSS v1.9.9 — Final Docking checkpoint fix
Requires existing FW-DDS v0.2. No DDS change. ABORT old NSS before replacing.
DOCK now accepts a staging volume at 20m (+/-0.35m axial, <=0.15m lateral, <0.02m/s, original final angular criteria for 5s). DOCK20 unchanged.
Distance-dependent lateral corridor and hysteresis for final approach; existing host authorization and connection verification remain. Combined lateral correction continues in axial travel. BOOST GATE and CHECKPOINT diagnostics. Sustained thrust safety guards retained; very small errors may still stall; no guaranteed minimum thrust near hull. No changes to unloading, no automatic undock or recharge.
Test from existing 20.2m position with clear corridor, Rorqual fixed, PAM/drills off, player outside sensors and RC. Supervise; ABORT if unsafe. Final minimum distance and ray geometry remain experimental. Static inspection only; not compiled or tested in game.
