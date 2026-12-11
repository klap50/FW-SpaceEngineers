FW NSS 1.9 - experimental rotation fix
Based on 1.8. DOCK20 / ALIGN / RELEASE / ABORT unchanged.
Removes initial 60 degree attitude limits and handles near-180 degree rotation using axis-angle. Translation waits for attitude and angular speed convergence. Existing axial 19-100m, lateral <=10m, static mothership, sensors, camera and PAM-off requirements remain. Test only with clear space around entire drone, ideally 40-60m from port; abort if rotation diverges. No game compilation or flight validation performed.
