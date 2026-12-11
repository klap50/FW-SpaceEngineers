FW-NSS v1.9.6 - Precision Navigation (experimental)
Install Script.cs in CPU-FWNavigation. Run ABORT before replacing prior version.
Keep PAM disabled, Rorqual stationary, sensors/cameras enabled and path clear.
DOCK20: coarse lateral alignment, combined approach within 0.25 m (0.35 m hysteresis), fine lateral near target. Axial raycast and wide sensors required. Final position and orientation tolerances unchanged.
Fine boost permitted below 0.20 m, with pulse duration and stopping-speed cap based on remaining margin. 12 attempts total retained. Stall timeout bounded at 15-22 seconds; overall timeout unchanged.
BOOST MARGIN reports distance beyond stage tolerance. Actual thrust is sampled before writing current tick overrides.
RELEASE when READY MANUAL; ABORT cancels. No automatic final docking.
Static review and ZIP integrity checked; not compiled or tested in Space Engineers.
