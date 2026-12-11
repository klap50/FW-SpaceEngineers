FW-NSS v1.9.7 - Sustained Thrust Control (experimental)
Install Script.cs in CPU-FWNavigation after ABORT in the previous version.
Run REFRESH after hardware changes. Keep PAM off, Rorqual stationary and path clear. Start at 50-80 m with clear surroundings; stay outside sensor range. DOCK20 starts; ABORT cancels; RELEASE only at READY MANUAL.
Replaces 120 ms pulses with a ramp from 0.8 m/s2 toward available directional thrust over 1.5 s, up to 3 s per attempt, subject to predicted speed and braking margin. Up to 100% override only during SUSTAIN. Stops boost when measured motion crosses release threshold or guard fails. 12 attempts per travel stage, 45 s maximum stalled recovery, original 240 s overall timeout. Original gyro, DDS, sensors, raycast and final positioning preserved.
BOOST PEAK CMD is maximum commanded force this maneuver, not a measured breakaway threshold. No persistent learning implemented. Actual thrust is sampled before current tick overrides. Speed guards are estimates, not guarantees. Fine movement may still stall if the required force exceeds the safe speed envelope.
Static review and archive integrity checked; not compiled or tested in game.
