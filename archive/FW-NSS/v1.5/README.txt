FW NSS 1.5 - experimental Space Engineers vanilla
Starts MONITOR. PAMAUTO enabled by default. LOG displays last 50 phase changes and brakes for 30 seconds; LIVE returns; LOGCLEAR clears. CALRESET resets learned factor.
Mining accepts state suffixes. Extraction inference requires recent mining, reverse velocity, <=1 m/s, within 60m and 120s of last mining. This is not proof of tunnel clearance. No automatic escape or dynamic docking. RESET at rest releases lock into MONITOR; PAM must be enabled manually.
Calibration uses >=0.5s windows during active automatic braking only, with direction checks and asymmetric smoothing. No guarantee of stopping distance.
Test MONITOR first, then isolated BRAKE in clear space (manual BRAKE does not train calibration). No game compilation performed.
