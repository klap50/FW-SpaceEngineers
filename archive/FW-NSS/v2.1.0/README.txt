FW-NSS v2.1.0 - Intelligent Mission Supervisor (experimental)
Base: v2.0.1; docking and DDS protocol unchanged.
Default MONITOR. Enable GUARD only in a supervised PAM mission. ARM is legacy, not recommended with PAM.
GUARD brakes only on detected obstacle in aligned forward/rear TRANSIT or RETURNING, speed >=0.5 m/s, in space, PAM running, DDS fresh, >100 m from host, no recent mining context, no manual control. Other situations alert only, including blind or unavailable scans. This is not full collision avoidance.
BRAKE stops PAM and enters HOLD. RESET when stopped releases hold; re-enable PAM manually and verify route before restarting. No automatic resume or return.
LOG / LIVE: session event history. GUARD ALERTS counts contact changes while moving in GUARD. DOCK ARRIVALS counts observed transitions to connected. DOCK MASS DROP EST is estimated net physical mass decreases during connected intervals, not verified ore deliveries; physical mass can be unreliable when connected. All counters reset on recompile/restart.
Install into CPU-FWNavigation while docked and PAM job stopped. Compile, run PAMAUTO, MONITOR, then GUARD only for supervised test. Keep v2.0.1 backup.
Static checks only; not compiled in Space Engineers.
