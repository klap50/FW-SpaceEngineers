FW-NSS v2.2.6-alpha1 — experimental manual prealignment
Based on v2.2.5. PAM automatic admission unchanged. DDS and final connector handshake unchanged.
Install in CPU-FWNavigation on miner 02 only, PAM off and ship stopped.
REFRESH; CAMCHECK (individually). All six cameras must report OK.
SETDOCK FW-Dock-01 (optional, persisted in Custom Data).
PAMDOCK OFF; MONITOR; REC ON. If previous failed state: PAMDOCK RESET while stationary and PAM OFF.
Manual DOCK: test first from 45–60m axial, 12–15m lateral, zero velocity, clear space; then increase lateral offset gradually.
Wide capture requires >=37m axial, <=100m axial, <=50m lateral, six correctly oriented cameras. Stops below 35m axial or >51m lateral.
Prealignment lateral speed target 0.5m/s; existing thrust controller and sensor checks retained. Single ray is not volumetric clearance. No asteroid evasion.
ABORT if unsafe. Save and run fwlogs for review. Do not enable PAMDOCK ON for experimental tests.
No in-game compilation or physics testing performed.
