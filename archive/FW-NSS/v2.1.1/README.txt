FW NSS v2.1.1 - Context & Calibration
Install over NSS only, while docked and PAM stopped. DDS unchanged.
Starts MONITOR. PAMAUTO then GUARD for supervised testing. XY/job/drop positioning and path transitions are passive; 10s mining context grace. Unknown phases passive. Existing host zone and blind-motion limits remain.
Ore accounting samples own grid inventories; net ore removed while docked is an estimate, not verified delivery. Docked mass estimated from last free-flight mass and ore delta; unavailable if started docked. Session-only.
Automatic brake learning disabled. CALRESET clears factor. CALBRAKE is optional manual full-stop test only in clear space, PAM disabled, no pilot, speed >=2m/s, no gravity. RESET releases HOLD; check dampeners before restarting PAM. Calibration is experimental and default factor unvalidated.
LOG shows brake event with position, speed, PAM phase and hit distance. Dock controller unchanged except version string. Not compiled in game.
