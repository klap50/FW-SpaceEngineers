FW NSS v1.9.5 - Experimental Dynamic Thrust Boost
Based on v1.9.4. DOCK20 only; no automatic connection.
Replaces gyro wake pulses with mass-scaled thrust pulses of 0.8, 1.2, 1.6 m/s2, up to 0.12 s each and 0.65 s spacing. Maximum 12 per approach. Only during aligned, cleared travel, with remaining error >0.20 m, low speed and adequate projected braking. Near target normal PI control. Existing sensor, camera, alignment, envelope and timeout checks preserved. No-progress abort now also covers fine position corrections.
BOOST, BOOST ATTEMPTS, BRAKE CAP and thrust telemetry in active report. ABORT before replacing script; PAM off; static Rorqual; clear test area. Test manually first. Not compiled or tested in game; physical response not guaranteed.
