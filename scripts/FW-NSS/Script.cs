// FW NSS 2.2.6-alpha1 - Space Engineers vanilla. Starts in monitor mode.
IMyRemoteControl rc;
IMyProgrammableBlock pam;
IMyCameraBlock front, rear, camLeft, camRight, camUp, camDown;
IMySensorBlock sf, sr;
IMyShipConnector dock;
IMyTextPanel panel;
List<IMyThrust> thr = new List<IMyThrust>();
List<IMyGyro> gyros = new List<IMyGyro>();
List<IMyShipDrill> drills = new List<IMyShipDrill>();
List<MyDetectedEntityInfo> hits = new List<MyDetectedEntityInfo>();
string mode = "MONITOR", last = "Waiting", scan = "Not scanned";
double  prevSpeed=-1,  measured, learned=1, nominal, massNow, forceNow, safeSpeed, scanRange, scanAge=999, clearRemaining, lastStop;
int interventions, samples, reportTick;
Dictionary<long,bool> saved = new Dictionary<long,bool>();
bool savedDamp, locked;
double obstacle=-1;
public void Save(){ PersistSafety(); RecPersist(); }
void Persist(){ PersistSafety(); RecPersistSafety(); }
void PersistSafety(){
 if(approachActive){recoveryStorage=(handover=="DOCKING"?"PAMDOCK_ACTIVE":"DOCK20_ACTIVE")+SensorBackupText();return;}
 if(!locked && (handover=="STOPPING" || handover=="DOCKING" || handover=="HAND_BACK" || handover=="FAILED")){recoveryStorage="PAMDOCK_PENDING";return;}
 if(!locked){recoveryStorage="";return;}
 var b=new StringBuilder(savedDamp?"1":"0");
 foreach(var p in saved)b.Append(";").Append(p.Key).Append(":").Append(p.Value?1:0);
 recoveryStorage=b.ToString();
}
void Recover(){
 if(string.IsNullOrEmpty(recoveryStorage))return;
 if(recoveryStorage.StartsWith("PAMDOCK_")){if(recoveryStorage.StartsWith("PAMDOCK_ACTIVE"))RestoreSensorStorage(recoveryStorage);if(pam!=null)pam.Enabled=false;foreach(var t in thr)t.ThrustOverridePercentage=0;foreach(var g in gyros)g.GyroOverride=false;if(rc!=null){rc.SetAutoPilotEnabled(false);rc.DampenersOverride=true;}handover="FAILED";pamDockEnabled=false;mode="MONITOR";handoverNote="Recovered interrupted handover; PAM OFF";last="Interrupted PAM handover; manual recovery required";Persist();return;}
 if(recoveryStorage.StartsWith("DOCK20_ACTIVE")){RestoreSensorStorage(recoveryStorage);foreach(var t in thr)t.ThrustOverridePercentage=0;foreach(var g in gyros)g.GyroOverride=false;if(rc!=null)rc.DampenersOverride=true;recoveryStorage="";last="Interrupted DOCK20 released";RecPersistSafety();return;}
 var parts=recoveryStorage.Split(';');savedDamp=parts[0]=="1";
 for(int i=1;i<parts.Length;i++){var p=parts[i].Split(':');long id;if(p.Length==2 && long.TryParse(p[0],out id))saved[id]=p[1]=="1";}
 locked=true;mode="HOLD";Runtime.UpdateFrequency=UpdateFrequency.Update1;last="Recovered emergency lock";
}
void Release(){
 foreach(var t in thr){bool was;if(saved.TryGetValue(t.EntityId,out was)){t.ThrustOverridePercentage=0;t.Enabled=was;}}
 rc.DampenersOverride=true;locked=false;saved.Clear();Persist();Runtime.UpdateFrequency=UpdateFrequency.Update10;
}

bool haveClear, calibration;
// Session-only supervisor statistics. Never use inferred cargo mass for flight control.
string guardState="PASSIVE", guardLogged="", contactLogged="";
int guardAlerts, dockArrivals;
bool wasDocked, dockSeenOnce, serviceSample;
double dockMassLow, deliveredEstimate, oreNow, oreSampleTime=-999, freeMass, freeOre;
List<IMyTerminalBlock> oreBlocks=new List<IMyTerminalBlock>();
List<MyInventoryItem> oreItems=new List<MyInventoryItem>();
void SampleOre(){
 oreBlocks.Clear(); GridTerminalSystem.GetBlocksOfType(oreBlocks,b=>b.CubeGrid==Me.CubeGrid && b.HasInventory);
 double total=0;
 foreach(var b in oreBlocks)for(int i=0;i<b.InventoryCount;i++){
  oreItems.Clear(); b.GetInventory(i).GetItems(oreItems);
  foreach(var item in oreItems)if(item.Type.TypeId.ToString()=="MyObjectBuilder_Ore")total+=(double)item.Amount;
 }
 oreNow=total;oreSampleTime=clock;
}
const double GuardHostZone=100, GuardMinSpeed=0.5;
void GuardStatus(string value){
 guardState=value;
 if(value!=guardLogged){Log("GUARD: "+value);guardLogged=value;}
}
void TrackDock(bool connected,double ore){
 if(!dockSeenOnce){dockSeenOnce=true;wasDocked=connected;serviceSample=connected;dockMassLow=ore;return;}
 if(connected && !wasDocked){dockArrivals++;serviceSample=true;dockMassLow=Math.Max(ore,freeOre);Log("GRID dock arrival #"+dockArrivals);}
 if(connected && serviceSample){double low=Math.Min(dockMassLow,ore);deliveredEstimate+=Math.Max(0,dockMassLow-low);dockMassLow=low;}
 if(!connected && wasDocked){serviceSample=false;Log("GRID departure");}
 wasDocked=connected;
}
void GuardEvaluate(bool danger,string why,bool aligned,double speed){
 if(mode!="GUARD"){GuardStatus(mode=="MONITOR"?"PASSIVE":"MANUAL ARM/HOLD");return;}
 if(danger){if(why!=contactLogged){guardAlerts++;Log("CONTACT: "+why);}contactLogged=why;}else contactLogged="";
 if(rc.IsUnderControl){GuardStatus("PILOT - ALERT ONLY");return;}
 if(!pamAware || !pam.IsWorking){GuardStatus("PAM UNAVAILABLE - ALERT ONLY");return;}
 if(effectivePhase!="TRANSIT" && effectivePhase!="RETURNING"){GuardStatus("PHASE " + effectivePhase + " - ALERT ONLY");return;}
 if(miningHistory || miningContextUntil>clock){GuardStatus("RECENT MINING - ALERT ONLY");return;}
 if(dockId==0 || clock-dockSeen>3){GuardStatus("DDS STALE - ALERT ONLY");return;}
 if(Vector3D.Distance(dock.GetPosition(),dockPos)<GuardHostZone){GuardStatus("HOST ZONE - ALERT ONLY");return;}
 if(rc.GetNaturalGravity().Length()>0.1){GuardStatus("GRAVITY - ALERT ONLY");return;}
 if(!aligned){GuardStatus("BLIND - ALERT ONLY");return;}
 if(speed<GuardMinSpeed){GuardStatus("LOW SPEED - ALERT ONLY");return;}
 if(danger){GuardStatus("INTERVENTION");Brake("GUARD: "+why);return;}
 if(!haveClear){GuardStatus("SCAN UNVERIFIED - ALERT ONLY");return;}
 GuardStatus("TRANSIT WATCH");
}
double calTime, calStart, calImpulse, clock, logUntil;
bool calRequested;
string lastLogged="";
Queue<string> events=new Queue<string>();
Vector3D miningPos, miningDir;
bool miningHistory;
double miningTime, miningContextUntil;
long extractionAsteroid;
double extractionContactAt=-999, extractionNoticeAt=-999;
Vector3D extractionContactPos;
bool ExtractionSensorGrace(MyDetectedEntityInfo h,double speed,Vector3D dir){
 // Only a previously seen mining asteroid, only during bounded reverse extraction,
 // and only with a fresh clear ray covering the stopping envelope.
 return mode=="GUARD" && Prefix(pamState.ToUpperInvariant(),"RETURNING TO DOCK")
  && h.Type==MyDetectedEntityType.Asteroid && h.EntityId==extractionAsteroid && extractionAsteroid!=0
  && clock-extractionContactAt<=25 && Vector3D.Distance(rc.GetPosition(),extractionContactPos)<=35
  && speed<=2.5 && miningDir.Length()>0.9 && Vector3D.Dot(dir,miningDir)<-0.8
  && haveClear && scanAge<=0.25 && Vector3D.Dot(clearDir,dir)>0.9999
  && clearRemaining>=lastStop+speed*Reaction+Margin;
}
void Log(string message){
 if(events.Count>=50)events.Dequeue();
 events.Enqueue(clock.ToString("0.0")+"s "+message);
 RecEvent(message);
}
bool Prefix(string s,string p){return s==p || s.StartsWith(p+" ",StringComparison.Ordinal);}

Vector3D clearDir, brakeDir;
string phase="CRUISE", pamState="UNKNOWN", effectivePhase="CRUISE";
bool pamAware=true, tunnel=false;
const double TunnelSpeed=1.0;
string ReadPamState(){
 if(pam==null || !pam.IsWorking) return "OFFLINE";
 string info=pam.DetailedInfo ?? "";
 foreach(string raw in info.Split('\n')){
  string line=raw.Trim();
  if(line.StartsWith("State:",StringComparison.OrdinalIgnoreCase)) return line.Substring(6).Trim();
 }
 return "UNKNOWN";
}
void UpdatePhase(bool mining,double speed){
 pamState=ReadPamState(); string st=pamState.ToUpperInvariant();
 effectivePhase=phase; tunnel=false;
 if(Prefix(st,"MINING") || Prefix(st,"FLYING TO XY POSITION") || Prefix(st,"FLYING TO JOB POSITION") || Prefix(st,"FLYING TO JOB AREA") || Prefix(st,"FLYING TO PATH") || Prefix(st,"EXTRACTING") || Prefix(st,"LEAVING TUNNEL") || Prefix(st,"RETRACTING") || Prefix(st,"FLYING BACKWARD"))miningContextUntil=clock+10;
 if(!pamAware || phase=="DOCKING") {miningHistory=false;return;}
 if(st=="OFFLINE" || st=="UNKNOWN"){effectivePhase=st;miningHistory=false;return;}
 Vector3D pos=rc.GetPosition();
 Vector3D vel=rc.GetShipVelocities().LinearVelocity;
 if(Prefix(st,"MINING")){
  effectivePhase="MINING";tunnel=mining && !rc.IsUnderControl;
  if(!miningHistory){miningDir=Vector3D.Zero;extractionAsteroid=0;extractionContactAt=-999;}
  miningHistory=true;miningTime=clock;miningPos=pos;
  if(speed>0.2)miningDir=vel/speed;
 } else if(Prefix(st,"EXTRACTING") || Prefix(st,"LEAVING TUNNEL") || Prefix(st,"RETRACTING") || Prefix(st,"FLYING BACKWARD") || Prefix(st,"RETURNING TO DOCK") || Prefix(st,"RETURNING")){
  effectivePhase=(Prefix(st,"EXTRACTING") || Prefix(st,"LEAVING TUNNEL") || Prefix(st,"RETRACTING") || Prefix(st,"FLYING BACKWARD"))?"EXTRACTING":"RETURNING";
  bool recent=miningHistory && clock-miningTime<120 && Vector3D.Distance(pos,miningPos)<60;
  bool reverse=speed>0.2 && miningDir.Length()>0.9 && Vector3D.Dot(vel/speed,miningDir)<-0.8;
  if(recent && reverse && speed<=TunnelSpeed && !rc.IsUnderControl){effectivePhase="EXTRACTING";tunnel=true;}
  if(!recent || speed>TunnelSpeed)miningHistory=false;
 } else {
  bool recentPath=Prefix(st,"FLYING TO PATH") && miningHistory && clock-miningTime<120 && Vector3D.Distance(pos,miningPos)<60;
  if(!recentPath)miningHistory=false;
  if(Prefix(st,"FLYING TO XY POSITION") || Prefix(st,"FLYING TO JOB POSITION") || Prefix(st,"FLYING TO JOB AREA") || Prefix(st,"FLYING TO DROP POS"))effectivePhase="MINING POSITION";
  else if(Prefix(st,"FLYING TO PATH"))effectivePhase="PATH TRANSITION";
  else if(Prefix(st,"FLYING ALONG PATH"))effectivePhase="TRANSIT";
  else if(Prefix(st,"FLYING TO DOCK AREA"))effectivePhase="RETURNING";
  else if(Prefix(st,"DOCKING") || Prefix(st,"APPROACHING DOCK") || Prefix(st,"ALIGNING") || Prefix(st,"RETRY DOCKING"))effectivePhase="DOCK APPROACH";
  else if(Prefix(st,"UNDOCKING"))effectivePhase="DEPARTURE";
  else if(Prefix(st,"UNLOADING") || Prefix(st,"CHARGING BATTERIES"))effectivePhase="SERVICE";
  else effectivePhase="UNKNOWN";
 }
}
bool IgnoreHit(MyDetectedEntityInfo h,double speed){
 return tunnel && speed<=TunnelSpeed && h.Type==MyDetectedEntityType.Asteroid;
}
const double Reaction=2, Margin=10, Derate=0.65;
public Program(){ listener=IGC.RegisterBroadcastListener("FW.DDS.2"); Init(); Runtime.UpdateFrequency=UpdateFrequency.Update10; RecLoad(); LoadDockTarget(); Recover(); RecEvent("SESSION START: "+last); }
string Normalize(string s){return s.Trim().Replace(" ", "").ToUpperInvariant();}
T Find<T>(string n) where T:class, IMyTerminalBlock {
 var l=new List<T>(); GridTerminalSystem.GetBlocksOfType(l,b=>b.CubeGrid==Me.CubeGrid && Normalize(b.CustomName)==Normalize(n)); return l.Count==1?l[0]:null;
}
void Diagnose<T>(string n, T block) where T:class, IMyTerminalBlock {
 var l=new List<T>(); GridTerminalSystem.GetBlocksOfType(l,b=>b.CubeGrid==Me.CubeGrid);
 Echo(n+": "+(block!=null?"OK":"MISSING / DUPLICATE"));
 if(block==null)foreach(var b in l)Echo("  Found: ["+b.CustomName+"]");
}
void Init(){
 panel=Find<IMyTextPanel>("Navigation!LCD!");
 rc=Find<IMyRemoteControl>("FW-Miner-RC [PAM]"); pam=Find<IMyProgrammableBlock>("CPU-FWMining [PAM]");
 dock=Find<IMyShipConnector>("FW-Miner-Dock [PAM]"); front=Find<IMyCameraBlock>("FW-CAM-Front"); rear=Find<IMyCameraBlock>("FW-CAM-Rear");
 sf=Find<IMySensorBlock>("FW-Sensor-Front"); sr=Find<IMySensorBlock>("FW-Sensor-Rear");
 if(front!=null)front.EnableRaycast=true; if(rear!=null)rear.EnableRaycast=true;
 camLeft=Find<IMyCameraBlock>("FW-CAM-Left");camRight=Find<IMyCameraBlock>("FW-CAM-Right");camUp=Find<IMyCameraBlock>("FW-CAM-Up");camDown=Find<IMyCameraBlock>("FW-CAM-Down");
 foreach(var c in new[]{camLeft,camRight,camUp,camDown})if(c!=null)c.EnableRaycast=true;
 thr.Clear(); gyros.Clear(); drills.Clear();
 GridTerminalSystem.GetBlocksOfType(thr,b=>b.CubeGrid==Me.CubeGrid);
 GridTerminalSystem.GetBlocksOfType(gyros,b=>b.CubeGrid==Me.CubeGrid);
 GridTerminalSystem.GetBlocksOfType(drills,b=>b.CubeGrid==Me.CubeGrid);
}
public void Main(string argument,UpdateType source){
 string cmd=(argument??"").Trim().ToUpperInvariant();
 // Always execute original control loop first, even for diagnostic commands.
 MainFlight(argument??"",source);
 if(Runtime.CurrentInstructionCount>Runtime.MaxInstructionCount*0.65){if(cmd.StartsWith("EXPORTLOG") || cmd=="DEBUG" || cmd.StartsWith("REC ") || cmd=="LOGCLEAR")Echo("REC command deferred: retry while stationary");return;}
 try{
  if(cmd!="" && cmd!="LOGCLEAR" && !cmd.StartsWith("EXPORTLOG") && cmd!="DEBUG" && !cmd.StartsWith("REC "))RecEvent("COMMAND "+cmd);
  if(!RecCommand(cmd))RecSafeTick();
 }catch(Exception e){recError=RT(e.Message);Echo("REC diagnostic error: "+recError);}
}
void MainFlight(string argument,UpdateType source){
 string cmd=argument.Trim().ToUpperInvariant();
 double dt=Runtime.TimeSinceLastRun.TotalSeconds;
 if(dt<0)dt=0;
 scanAge+=dt;clock+=dt; ReceiveDock();
 if(cmd=="SAFE"){SafeStop();return;}
 if(cmd=="CAMCHECK" && !approachActive && !locked && handover=="IDLE"){CameraCheck();return;}
 if(cmd.StartsWith("SETDOCK ") && !approachActive && !locked && handover=="IDLE"){SetDockTarget(argument.Trim().Substring(8).Trim());return;}
 if(cmd=="LOG")logUntil=clock+30;
 if(cmd=="LIVE")logUntil=0;
 if(cmd=="LOGCLEAR"){events.Clear();lastLogged="";logUntil=0;}
 if(cmd=="CRUISE" || cmd=="APPROACH" || cmd=="DOCKING") {phase=cmd;haveClear=false;}
 if(cmd=="PAMAUTO")pamAware=true;
 if(cmd=="PAMOFF")pamAware=false;
 if(cmd=="CALRESET" && mode!="HOLD"){learned=1;samples=0;measured=0;calibration=false;}
 if(cmd=="CALBRAKE" && mode!="HOLD" && !approachActive && rc!=null && pam!=null && !pam.Enabled && dock!=null && dock.Status!=MyShipConnectorStatus.Connected && !rc.IsUnderControl && rc.GetNaturalGravity().Length()<0.1 && rc.GetShipSpeed()>=2){calRequested=true;Brake("Calibration brake");calRequested=false;}

 if(cmd=="REFRESH" && mode!="HOLD" && !approachActive){Init();mode="MONITOR";haveClear=false;}
 if(cmd=="MONITOR" && mode!="HOLD" && !approachActive)mode="MONITOR";
 if(cmd=="ARM" && mode!="HOLD" && !approachActive){mode="ARMED";haveClear=false;}
 if(cmd=="GUARD" && mode!="HOLD" && !approachActive){mode="GUARD";pamAware=true;phase="CRUISE";haveClear=false;contactLogged="";Log("GUARD enabled (experimental)");}
 if(cmd=="RESET" && mode=="HOLD" && rc!=null && rc.GetShipSpeed()<0.2){Release();mode="MONITOR";last="Hold released; enable PAM manually";haveClear=false;calibration=false;miningHistory=false;Log("RESET");}
 if(rc==null || pam==null || dock==null || front==null || rear==null || sf==null || sr==null){if(!locked)mode="MONITOR"; Echo("FW NSS 2.2.6-alpha1 - BLOCK CHECK");
 Diagnose("Remote",rc); Diagnose("PAM",pam); Diagnose("Dock",dock);
 Diagnose("Front camera",front); Diagnose("Rear camera",rear);
 Diagnose("Front sensor",sf); Diagnose("Rear sensor",sr); return;}
 if((cmd=="DOCK20" || cmd=="ALIGN" || cmd=="DOCK" || cmd=="RESUME") && !approachActive && !locked && handover!="STOPPING" && handover!="HAND_BACK" && handover!="FAILED") StartApproach(cmd=="DOCK" || cmd=="RESUME");
 if((cmd=="DOCK20" || cmd=="ALIGN" || cmd=="DOCK" || cmd=="RESUME") && locked)last="DOCK20 rejected: RESET emergency lock first";
 if(approachActive){
  if(cmd=="PAMDOCK OFF") {pamDockEnabled=false;EndApproach("PAMDOCK operator abort",false);return;}
  if(cmd=="RELEASE"){if(approachStatus=="READY MANUAL")EndApproach("20m aligned; reverse manually",true);else last="RELEASE denied: not stable; ABORT to cancel";return;}
  if(cmd=="BRAKE"){EndApproach("Operator brake",false);Brake("Manual brake");return;}
  if(cmd=="ABORT" || cmd=="STOP" || cmd=="MONITOR" || cmd=="RESET" || cmd=="REFRESH"){EndApproach("Operator abort",false);return;}
  ApproachTick(dt);return;
 }
 if(HandoverTick(cmd))return;
 if(cmd=="UNLOAD") {if(dock.Status==MyShipConnectorStatus.Connected && dock.OtherConnector!=null && dock.OtherConnector.EntityId==servicePort && dock.OtherConnector.CubeGrid.EntityId==serviceGrid) serviceActive=true; else last="UNLOAD rejected: no verified dock in this session";}
 if(cmd=="ABORT" || cmd=="STOP" || cmd=="UNDOCK")serviceActive=false;
 if(cmd=="UNDOCK")last="UNDOCK manual only: stop service first";
 if(serviceActive && !pam.Enabled) ServiceTick();
 if(cmd=="BRAKE" && dock.Status!=MyShipConnectorStatus.Connected) Brake("Manual brake");
 if(mode=="HOLD"){
 Hold(); double hs=rc.GetShipSpeed();
 if(calibration){
  Vector3D hv=rc.GetShipVelocities().LinearVelocity;
  if(dt<=0 || dt>0.3 || rc.GetNaturalGravity().Length()>=0.1 || (hs>0.5 && Vector3D.Dot(hv/hs,brakeDir)<0.97)){calibration=false;Log("CAL discarded: timing or direction");}
  else {
   double actual=0;foreach(var t in thr)if(t.IsWorking)actual+=Math.Max(0,Vector3D.Dot(t.WorldMatrix.Backward,-brakeDir))*t.CurrentThrust;
   double m=rc.CalculateShipMass().PhysicalMass;
   if(m>0 && hs>0.5){calImpulse+=actual/m*dt;calTime+=dt;}
   if(hs<=0.5){
    double dv=calStart-hs;
    if(calTime>=0.5 && calImpulse>0.1 && dv>1){measured=dv/calTime;double ratio=Math.Max(0.05,Math.Min(1,dv/calImpulse));learned=Math.Min(learned,ratio);samples++;Log("CAL accepted: "+ratio.ToString("0.00"));}
    else Log("CAL discarded: insufficient sample");
    calibration=false;
   }
  }
 }
 prevSpeed=hs; Report(hs,lastStop,"HOLD");return;
}
 Vector3D v=rc.GetShipVelocities().LinearVelocity; double speed=v.Length();
 bool connected=dock.Status==MyShipConnectorStatus.Connected;
 if(clock-oreSampleTime>=1 || !dockSeenOnce || connected!=wasDocked)SampleOre();
 if(!connected){massNow=rc.CalculateShipMass().PhysicalMass;freeMass=massNow;freeOre=oreNow;}
 else massNow=freeMass>0?Math.Max(0,freeMass+oreNow-freeOre):0;
 TrackDock(connected,oreNow);
 if(dock.Status==MyShipConnectorStatus.Connected){haveClear=false;forceNow=0;safeSpeed=0;pamState=ReadPamState();effectivePhase="DOCKED";tunnel=false;GuardStatus(mode=="GUARD"?"DOCKED - ALERT ONLY":"PASSIVE");Report(speed,0,"DOCKED");return;}
 bool mining=false; foreach(var d in drills) if(d.Enabled && d.IsWorking) mining=true;
 string oldPhase=effectivePhase; UpdatePhase(mining,speed); if(oldPhase!=effectivePhase)haveClear=false;
 if(speed<0.5){haveClear=false;safeSpeed=0;forceNow=0;GuardStatus(mode=="GUARD"?"LOW SPEED - ALERT ONLY":"PASSIVE");Report(speed,0,"Stationary");return;}
 Vector3D dir=v/speed;
 double force=0; foreach(var t in thr) if(t.IsWorking) force+=Math.Max(0,Vector3D.Dot(t.WorldMatrix.Backward,-dir))*t.MaxEffectiveThrust;
 double mass=rc.CalculateShipMass().PhysicalMass;
 massNow=mass;forceNow=force;
 nominal=mass>0?force/mass:0;
 double accel=Math.Max(0,nominal*Derate*learned-Vector3D.Dot(rc.GetNaturalGravity(),dir));
 double stop=accel>0.01?speed*speed/(2*accel):10000;
 lastStop=stop;
 double range=Math.Max(15,stop+speed*Reaction+Margin);
 obstacle=-1;
 IMyCameraBlock cam=Vector3D.Dot(front.WorldMatrix.Forward,dir)>Vector3D.Dot(rear.WorldMatrix.Forward,dir)?front:rear;
 IMySensorBlock sensor=cam==front?sf:sr;
 bool aligned=Vector3D.Dot(cam.WorldMatrix.Forward,dir)>0.97;
 if(haveClear){clearRemaining=Math.Max(0,clearRemaining-speed*dt);if(Vector3D.Dot(clearDir,dir)<0.9999 || scanAge>1)haveClear=false;}
 bool danger=false; string why="";
 scanRange=cam.AvailableScanRange;
 Vector3D target=cam.GetPosition()+dir*(range+speed);
 if(aligned && cam.IsWorking && cam.CanScan(target)){
  var hit=cam.Raycast(target); scanAge=0;scan="Clear ray";haveClear=false;
  if(!hit.IsEmpty() && hit.EntityId!=Me.CubeGrid.EntityId){scan=hit.Name;if(hit.HitPosition.HasValue)obstacle=Vector3D.Distance(cam.GetPosition(),hit.HitPosition.Value);if(!IgnoreHit(hit,speed)){danger=true;why="Ray: "+hit.Name;}else scan="Tunnel asteroid allowed";}
  else if(hit.IsEmpty()){haveClear=true;clearRemaining=range+speed;clearDir=dir;}
 } else scan=aligned?"Ray charging/unavailable":"Lateral motion - blind";
 if(aligned && sensor.IsWorking){hits.Clear();sensor.DetectedEntities(hits);foreach(var h in hits){
  if(h.EntityId==Me.CubeGrid.EntityId || h.IsEmpty())continue;
  if(effectivePhase=="MINING" && h.Type==MyDetectedEntityType.Asteroid){extractionAsteroid=h.EntityId;extractionContactAt=clock;extractionContactPos=rc.GetPosition();}
  if(IgnoreHit(h,speed))continue;
  if(!danger && ExtractionSensorGrace(h,speed,dir)){
   if(clock-extractionNoticeAt>=2){Log("GUARD EXTRACTION: known asteroid sensor; fresh clear ray; speed="+F(speed));extractionNoticeAt=clock;}
   continue;
  }
  if(!danger){danger=true;why="Sensor: "+h.Name;}
  break;
 }}
 if(tunnel){IMySensorBlock other=sensor==sf?sr:sf; if(other.IsWorking){hits.Clear();other.DetectedEntities(hits);foreach(var h in hits){if(h.EntityId!=Me.CubeGrid.EntityId && !h.IsEmpty() && !IgnoreHit(h,speed)){danger=true;why="Sensor: "+h.Name;break;}}}}
 double usable=haveClear?Math.Max(0,clearRemaining-Margin):0;
 safeSpeed=accel>0.01?Math.Max(0,Math.Sqrt(accel*accel*Reaction*Reaction+2*accel*usable)-accel*Reaction):0;
 double cap=tunnel?TunnelSpeed:phase=="DOCKING"?0.5:effectivePhase=="APPROACH"?10:50;
 safeSpeed=Math.Min(cap,safeSpeed);
 // Docking remains supervised: no automatic alignment or target exceptions.
 if(danger)last=why;
 if(mode=="ARMED" && phase!="DOCKING"){
  if(danger && speed>=0.5)Brake(why);
  else if(speed>cap)Brake("Phase speed exceeded");
  else if(!tunnel && speed>=0.5 && (!haveClear || range>clearRemaining+1))Brake("Insufficient verified scan");
 }
 if(mode=="GUARD" || mode=="MONITOR")GuardEvaluate(danger,why,aligned,speed);
 Report(speed,stop,mode=="HOLD"?"HOLD":danger?"OBSTACLE":scan);
}

// Explicit operator stop: disable both autonomous control paths before clearing overrides.
void SafeStop(){
 if(pam!=null){pam.TryRun("STOP");pam.Enabled=false;}
 pamDockEnabled=false;serviceActive=false;calibration=false;
 if(approachActive)RestoreSensors();
 approachActive=false;connecting=false;boostStarted=-1;boostState="IDLE";
 foreach(var t in thr){t.ThrustOverridePercentage=0;bool was;if(saved.TryGetValue(t.EntityId,out was))t.Enabled=was;}
 foreach(var g in gyros){g.Pitch=0;g.Yaw=0;g.Roll=0;g.GyroOverride=false;}
 foreach(var d in drills)d.Enabled=false;
 if(rc!=null){rc.SetAutoPilotEnabled(false);rc.DampenersOverride=true;}
 saved.Clear();locked=false;extractionAsteroid=0;extractionContactAt=-999;ClearHandWait();handover="IDLE";handoverNote="SAFE: PAM OFF; manual recovery";
 approachStatus="ABORTED";mode="MONITOR";haveClear=false;Runtime.UpdateFrequency=UpdateFrequency.Update10;
 last="SAFE: overrides released; verify stop";Log(last);Persist();Echo(last);
}
string ControlOwner(){
 if(approachActive || locked || handover=="STOPPING" || handover=="HAND_BACK" || handover=="FAILED")return "NSS";
 if(rc!=null && rc.IsUnderControl)return "MANUAL";
 return pam!=null && pam.Enabled?"PAM":"MANUAL / IDLE";
}
double gyroWatchSince=-1;
string GyroWatch(){
 if(rc==null || ControlOwner()!="PAM" || dock.Status==MyShipConnectorStatus.Connected){gyroWatchSince=-1;return "N/A";}
 double demand=0;int working=0;
 foreach(var g in gyros)if(g.IsWorking){working++;if(g.GyroOverride)demand=Math.Max(demand,Math.Sqrt(g.Pitch*g.Pitch+g.Yaw*g.Yaw+g.Roll*g.Roll));}
 if(working==0)return "NO WORKING GYRO - ALERT ONLY";
 double actual=rc.GetShipVelocities().AngularVelocity.Length();
 if(demand>0.05 && actual<0.005){if(gyroWatchSince<0)gyroWatchSince=clock;}else gyroWatchSince=-1;
 return (gyroWatchSince>=0 && clock-gyroWatchSince>=3?"STALL? - ALERT ONLY":"WATCH")+" cmd="+demand.ToString("0.000")+" actual="+actual.ToString("0.000");
}
void Brake(string why){
 if(pam!=null){pam.TryRun("STOP");pam.Enabled=false;}
 if(mode!="HOLD"){
 saved.Clear();foreach(var t in thr)saved[t.EntityId]=t.Enabled; savedDamp=rc.DampenersOverride;locked=true;Persist();
 Log("BRAKE: "+why+" | PAM="+pamState+" | phase="+effectivePhase+" | speed="+rc.GetShipSpeed().ToString("0.00")+" | hit="+obstacle.ToString("0.0")+"m | GPS="+rc.GetPosition());interventions++; prevSpeed=rc.GetShipSpeed();
 Vector3D bv=rc.GetShipVelocities().LinearVelocity;
 calibration=calRequested && prevSpeed>=2 && rc.GetNaturalGravity().Length()<0.1;
 if(calibration){brakeDir=Vector3D.Normalize(bv);calStart=prevSpeed;calTime=0;calImpulse=0;}
}
 mode="HOLD";Runtime.UpdateFrequency=UpdateFrequency.Update1;last=why;haveClear=false;Hold();
}
void Hold(){
 if(pam!=null)pam.Enabled=false;
 if(dock.Status==MyShipConnectorStatus.Connected){Release();mode="MONITOR";last="Docked; lock released";return;}
 rc.SetAutoPilotEnabled(false);
 Vector3D v=rc.GetShipVelocities().LinearVelocity;double speed=v.Length();
 bool gravity=rc.GetNaturalGravity().Length()>0.1;
 // Active lock is intended for space. In gravity retain dampeners and original enabled states.
 foreach(var t in thr){
  bool was; if(!saved.TryGetValue(t.EntityId,out was))continue;
  if(gravity || speed<=0.2){t.ThrustOverridePercentage=0;t.Enabled=was;continue;}
  bool braking=was && speed>0.2 && Vector3D.Dot(t.WorldMatrix.Backward,-v/speed)>0.10;
  if(braking){t.Enabled=true;t.ThrustOverridePercentage=1f;}
  else {t.ThrustOverridePercentage=0;t.Enabled=false;}
 }
 foreach(var g in gyros)g.GyroOverride=false;
 foreach(var d in drills)d.Enabled=false;
 rc.DampenersOverride=gravity || speed<=0.2;
}
void Report(double speed,double stop,string state){
 string key=effectivePhase+" / "+StableState(pamState);
 if(key!=lastLogged){Log(key);lastLogged=key;}

 if(mode=="HOLD" && (++reportTick%6)!=0)return;
 string s="FW // NSS v2.2.6-alpha1\nMODE: "+mode+"\nSTATE: "+state+"\nPAM: "+pamState+"\nPHASE: "+effectivePhase+"\nTUNNEL: "+(tunnel?"YES":"NO")+"\nSPEED: "+speed.ToString("0.0")+" m/s\nEST STOP: "+stop.ToString("0.0")+" m\nMASS: "+(dock.Status==MyShipConnectorStatus.Connected?(freeMass>0?massNow.ToString("0")+" kg (est)":"N/A (docked)"):massNow.ToString("0")+" kg")+"\nBRAKE FORCE: "+(forceNow/1000).ToString("0.0")+" kN\nREAL DECEL: "+measured.ToString("0.00")+" m/s2\nFACTOR: "+learned.ToString("0.00")+" / "+samples+(samples==0?" (UNCALIBRATED)":" (TEST)")+"\nSAFE SPEED EST: "+safeSpeed.ToString("0.0")+" m/s\nCAM RANGE: "+scanRange.ToString("0")+" m\nHIT RANGE: "+(obstacle<0?"N/A":obstacle.ToString("0.0")+" m")+"\nBOOST ATTEMPTS: "+boostAttempts+" / "+MaxBoostAttempts+"\nBOOST: "+boostState+"\nDAMPENERS: "+(rc.DampenersOverride?"ON":"OFF")+"\nLOCK: "+(locked?"ON":"OFF")+"\nSTOPS: "+interventions+"\nLAST: "+last+"\nCONNECT TRIES: "+handshakeAttempts+"\nCONNECT LAST: "+handshakeDetail;
 s+="\nSENSOR ENVELOPE: "+EnvelopeReport()+"\nDOCK STATUS: "+approachStatus;
 s+="\nGUARD: "+guardState+"\nGUARD ALERTS: "+guardAlerts+"\nDOCK ARRIVALS: "+dockArrivals+"\nORE REMOVED EST: "+(deliveredEstimate/1000).ToString("0.00")+" t (session)\nORE ONBOARD: "+(oreNow/1000).ToString("0.00")+" t";
 s+="\nPAMDOCK: "+(pamDockEnabled?"ON":"OFF")+" / "+handover+"\nHANDOVER: "+handoverNote;
 s+="\nOWNER: "+ControlOwner()+"\nGYRO WATCH: "+GyroWatch();
 s+=DockReport()+"\n"+RecStatus();
 if(clock<logUntil){var logText=new StringBuilder("FW NSS 2.2.6-alpha1 - LOG (LIVE to exit)\n");foreach(var e in events)logText.AppendLine(e);Echo(logText.ToString());}else Echo(s); var lcd=Me.GetSurface(0);lcd.ContentType=ContentType.TEXT_AND_IMAGE;lcd.FontSize=0.7f;lcd.WriteText(s); if(panel!=null){panel.ContentType=ContentType.TEXT_AND_IMAGE;panel.FontSize=0.65f;panel.WriteText(s);}
}

string StableState(string raw){
 string t=raw.Trim(); int i=t.LastIndexOf(' ');
 if(i>=0 && t.EndsWith("m",StringComparison.OrdinalIgnoreCase)){
  double d; if(double.TryParse(t.Substring(i+1,t.Length-i-2),out d))return t.Substring(0,i);
 }
 return t;
}
IMyBroadcastListener listener;
long dockSource, dockId, dockGrid;
Vector3D dockPos,dockForward,dockUp;
double dockSeen=-999;
string dockName="FW-Dock-01";
const string DockConfigPrefix="FW-NSS DockTarget=";
void LoadDockTarget(){
 foreach(string line in (Me.CustomData??"").Split('\n'))if(line.StartsWith(DockConfigPrefix,StringComparison.Ordinal)){
  string name=line.Substring(DockConfigPrefix.Length).Trim();if(ValidDockName(name))dockName=name;
 }
}
bool ValidDockName(string name){return name.Length>8 && name.Length<=40 && name.StartsWith("FW-Dock-",StringComparison.OrdinalIgnoreCase) && !name.Contains(" ") && !name.Contains(";");}
void SetDockTarget(string name){
 if(!ValidDockName(name)){Echo("SETDOCK rejected: use FW-Dock-01 or FW-Dock-02");return;}
 if(rc==null || pam==null || approachActive || locked || handover!="IDLE" || pam.Enabled || rc.IsUnderControl || rc.GetShipSpeed()>0.2){Echo("SETDOCK rejected: stationary, PAM OFF, IDLE required");return;}
 var b=new StringBuilder();foreach(string line in (Me.CustomData??"").Split('\n'))if(!line.StartsWith(DockConfigPrefix,StringComparison.Ordinal))b.AppendLine(line.TrimEnd('\r'));
 b.AppendLine(DockConfigPrefix+name);Me.CustomData=b.ToString();dockName=name;dockSeen=-999;dockId=0;dockGrid=0;dockSource=0;serviceActive=false;servicePort=0;serviceGrid=0;Log("SETDOCK "+name);Echo("Dock target: "+name);
}
bool SixCamerasOK(){
 if(rc==null)return false;var m=rc.WorldMatrix;
 var cams=new[]{front,rear,camLeft,camRight,camUp,camDown};var axes=new[]{m.Forward,m.Backward,m.Left,m.Right,m.Up,m.Down};
 for(int i=0;i<6;i++)if(cams[i]==null || !cams[i].IsWorking || !cams[i].EnableRaycast || Vector3D.Dot(cams[i].WorldMatrix.Forward,axes[i])<0.95)return false;
 return true;
}
void CameraCheck(){
 if(rc==null){Echo("Remote missing");return;}var m=rc.WorldMatrix;var cams=new[]{front,rear,camLeft,camRight,camUp,camDown};var axes=new[]{m.Forward,m.Backward,m.Left,m.Right,m.Up,m.Down};var names=new[]{"Front","Rear","Left","Right","Up","Down"};
 Echo("FW NSS cameras / "+dockName);for(int i=0;i<6;i++){var c=cams[i];Echo(names[i]+": "+(c==null?"MISSING / DUPLICATE":(!c.IsWorking?"OFFLINE":Vector3D.Dot(c.WorldMatrix.Forward,axes[i])<0.95?"WRONG ORIENTATION":"OK")+" range="+c.AvailableScanRange.ToString("0.0")));}Echo(SixCamerasOK()?"6 AXES OK":"PREALIGN NOT READY");
}
// Experimental manual capture only. Retain the original PAM admission limits.
bool wideCapture; double lateralClear=-999, lateralScanWait=-1;
Vector3D lateralClearDir;
const double WideMinAxial=35, WideMaxLateral=50;
string WideScan(Vector3D dir,double speed){
 IMyCameraBlock best=null;double dot=0.94;
 foreach(var c in new[]{front,rear,camLeft,camRight,camUp,camDown})if(c!=null && c.IsWorking){double d=Vector3D.Dot(c.WorldMatrix.Forward,dir);if(d>dot){best=c;dot=d;}}
 if(best==null)return "No camera along lateral travel";
 double length=Math.Max(10, speed*speed/0.2+5);
 var target=best.GetPosition()+dir*length;
 if(best.CanScan(target)){
  var hit=best.Raycast(target);if(!hit.IsEmpty())return "Lateral ray contact: "+hit.Name;
  lateralClear=clock;lateralClearDir=dir;lateralScanWait=-1;
 }
 if(clock-lateralClear<=0.75 && Vector3D.Dot(dir,lateralClearDir)>0.995)return "";
 if(lateralScanWait<0)lateralScanWait=clock;
 return clock-lateralScanWait>12?"Lateral scan timeout":"WAIT";
}
void ReceiveDock(){
 int budget=30;
 while(listener.HasPendingMessage && budget-->0){
  var msg=listener.AcceptMessage();
  if(!(msg.Data is MyTuple<string,long,long,Vector3D,Vector3D,Vector3D>))continue;
  var p=(MyTuple<string,long,long,Vector3D,Vector3D,Vector3D>)msg.Data;
  if(!string.Equals(p.Item1.Trim(),dockName,StringComparison.OrdinalIgnoreCase))continue;
  if(clock-dockSeen<3 && (msg.Source!=dockSource || p.Item2!=dockId))continue;
  dockSource=msg.Source;dockId=p.Item2;dockGrid=p.Item3;dockPos=p.Item4;dockForward=p.Item5;dockUp=p.Item6;dockSeen=clock;
 }
}
string DockReport(){
 if(clock-dockSeen>3)return "\nDDS: OFFLINE / STALE";
 Vector3D origin=dock!=null?dock.GetPosition():Me.GetPosition();
 return "\nDDS: LIVE "+dockName+"\nDDS DIST: "+Vector3D.Distance(origin,dockPos).ToString("0.0")+" m\nDDS AGE: "+(clock-dockSeen).ToString("0.0")+" s\nDDS GRID: "+dockGrid+"\nDDS XYZ: "+dockPos.ToString()+"\nDDS FORWARD: "+dockForward.ToString()+"\nDDS UP: "+dockUp.ToString();
}

// Experimental static-mothership approach and full docking.
bool approachActive;
Vector3D approachPort, approachForward, approachUp;
long approachSource, approachId, approachGrid;
bool fullDock, finalLeg, connecting;
double connectStart, handshakeStart=-1, handshakeNext;
int handshakeAttempts;
string handshakeDetail="IDLE";
long servicePort, serviceGrid;
string DockMode(){return fullDock?"DOCK":"DOCK20";}
double approachStart, alignedSince=-1;
bool coarseAligned; double coarseAlignedSince=-1;
string approachStatus="IDLE";
double HoldDistance {get{return fullDock && finalLeg?1.5:20;}}
bool ValidAxes(){return Math.Abs(dockForward.Length()-1)<0.01 && Math.Abs(dockUp.Length()-1)<0.01 && Math.Abs(Vector3D.Dot(dockForward,dockUp))<0.01;}
string ApproachReject(){
 if(clock-dockSeen>0.75)return "DDS stale (>0.75s)";
 if(dockGrid==0 || dockGrid==Me.CubeGrid.EntityId)return "Invalid DDS grid";
 if(!ValidAxes())return "Invalid dock axes";
 if(!dock.IsWorking)return "Miner connector not working";
 if(dock.Status!=MyShipConnectorStatus.Unconnected && !(fullDock && dock.Status==MyShipConnectorStatus.Connectable))return "Miner connector: "+dock.Status;
 if(rc.GetShipSpeed()>0.3)return "Speed "+rc.GetShipSpeed().ToString("0.000")+" m/s (>0.3)";
 if(rc.GetNaturalGravity().Length()>0.05)return "Natural gravity "+rc.GetNaturalGravity().Length().ToString("0.000")+" m/s2";
 if(rc.IsUnderControl)return "Pilot in control; exit Remote Control";
 if(!rc.IsWorking)return "Remote Control not working";
 if(pam.Enabled)return "Turn PAM OFF first";
 if(!front.IsWorking || !rear.IsWorking || !sf.IsWorking || !sr.IsWorking)return "Camera or sensor not working";
 if(!WideSensor(sf) || !WideSensor(sr) || !sf.DetectPlayers || !sr.DetectPlayers)return "Enable wide sensors and player detection";
 bool gyroOK=false;foreach(var g in gyros)if(g.IsWorking)gyroOK=true;
 if(!gyroOK)return "No working gyro";
 foreach(var t in thr)if(t.ThrustOverridePercentage>0.001f)return "Existing thrust override: "+t.CustomName;
 foreach(var g in gyros)if(g.GyroOverride)return "Existing gyro override: "+g.CustomName;
 foreach(var d in drills)if(d.Enabled)return "Turn drills OFF first";
 Vector3D offset=dock.GetPosition()-dockPos;
 double axial=Vector3D.Dot(offset,dockForward), lateral=(offset-dockForward*axial).Length();
 if(axial<(fullDock?1.35:19) || axial>100)return "Axial distance "+axial.ToString("0.00")+" m; require "+(fullDock?"1.35-100":"19-100");
 if(fullDock && axial<19.65){
  double resumeTol=axial>5?0.15:axial>2?0.08:0.05;
  if(lateral>resumeTol)return "Resume lateral error exceeds "+resumeTol.ToString("0.00")+" m; align manually";
  double cosTol=Math.Cos(0.5*Math.PI/180.0);
  if(Vector3D.Dot(dock.WorldMatrix.Forward,-dockForward)<cosTol || Vector3D.Dot(dock.WorldMatrix.Up,dockUp)<cosTol)return "Resume requires alignment <=0.5 deg";
  if(rc.GetShipSpeed()>0.02 || rc.GetShipVelocities().AngularVelocity.Length()>=0.005)return "Resume requires stationary ship";
 }
 if(dock.Status==MyShipConnectorStatus.Connectable && (!fullDock || axial>4))return "Connectable outside final approach";
 if(lateral>10 && !(handover=="IDLE" && fullDock && axial>=WideMinAxial+2 && lateral<=WideMaxLateral && SixCamerasOK()))return "Lateral error "+lateral.ToString("0.00")+" m; require <=10 or manual wide capture with six cameras and axial >=37m";

 // Require thrust in each of the six grid directions for positioning.
 var m=rc.WorldMatrix;
 foreach(var axis in new[]{m.Forward,m.Backward,m.Up,m.Down,m.Left,m.Right}){
  double force=0;foreach(var t in thr)if(t.IsWorking && Vector3D.Dot(t.WorldMatrix.Backward,axis)>0.99)force+=t.MaxEffectiveThrust;
  if(force<1)return "Missing effective thrust in one of six axes";
 }
 return "";
}
void StartApproach(bool automatic){
 fullDock=automatic;finalLeg=false;connecting=false;handshakeStart=-1;handshakeNext=0;handshakeAttempts=0;handshakeDetail="IDLE";
 string reason=ApproachReject();if(reason!=""){approachStatus="REJECTED";last=DockMode()+" rejected: "+reason;Log(last);return;}
 finalLeg=fullDock && Vector3D.Dot(dock.GetPosition()-dockPos,dockForward)<19.65;
 Vector3D captureOffset=dock.GetPosition()-dockPos;double captureAxial=Vector3D.Dot(captureOffset,dockForward);
 wideCapture=handover=="IDLE" && fullDock && !finalLeg && (captureOffset-dockForward*captureAxial).Length()>10;
 lateralClear=-999;lateralScanWait=-1;if(wideCapture)Log("PREALIGN CAPTURE axial="+F(captureAxial)+" lateral="+F((captureOffset-dockForward*captureAxial).Length()));
 serviceActive=false;servicePort=0;serviceGrid=0;approachPort=dockPos;approachForward=dockForward;approachUp=dockUp;approachSource=dockSource;approachId=dockId;approachGrid=dockGrid;
 boostAttempts=0; breakawayForce=0; boostStarted=-1;  boostNext=clock;  boostState="IDLE"; velocityIntegral=Vector3D.Zero; thrustStage=""; motionBest=double.MaxValue; motionProgress=clock; approachStart=clock;coarseAligned=false;coarseAlignedSince=-1;fineAlignSince=-1;angleBest=double.MaxValue;angleProgress=clock;approachClear=-999;alignedSince=-1;CaptureSensors();envelopeChanged=-999;approachActive=true;mode=DockMode();approachStatus="ALIGN";rc.SetAutoPilotEnabled(false);rc.DampenersOverride=true;Runtime.UpdateFrequency=UpdateFrequency.Update1;Log(DockMode()+(finalLeg?" resume final corridor":" start"));Persist();
}
void EndApproach(string reason,bool success){
 RestoreSensors();
 foreach(var t in thr)t.ThrustOverridePercentage=0;
 foreach(var g in gyros){g.Pitch=0;g.Yaw=0;g.Roll=0;g.GyroOverride=false;}
 rc.DampenersOverride=true;boostStarted=-1;boostState="IDLE";approachActive=false;Persist();mode="MONITOR";Runtime.UpdateFrequency=UpdateFrequency.Update10;haveClear=false;
 if(handover=="DOCKING"){handover=success && dock.Status==MyShipConnectorStatus.Connected?"HAND_BACK":"FAILED";handoverSince=clock;if(handover=="FAILED"){pamDockEnabled=false;handoverNote=reason;Log("PAMDOCK DOCK FAILED: "+reason);}Persist();}
 connecting=false;approachStatus=success?(dock.Status==MyShipConnectorStatus.Connected?"DOCKED":"READY MANUAL"):"ABORTED";last=reason;Log("DOCK20 "+reason);Report(rc.GetShipSpeed(),0,approachStatus);
}
Vector3D LimitVector(Vector3D v,double max){double l=v.Length();return l>max?v*(max/l):v;}
// Side correction is deliberately slow and requires both sensors with wide coverage.
// Sensor boxes are not a proof of clearance for the entire hull.

float[] sensorFrontOriginal, sensorRearOriginal;
bool narrowSensors;
double envelopeChanged=-999;
const double SensorHullMargin=0.65;
float[] SensorExtents(IMySensorBlock b){return new float[]{b.LeftExtend,b.RightExtend,b.TopExtend,b.BottomExtend,b.FrontExtend,b.BackExtend};}
void SetSensorExtents(IMySensorBlock b,float[] a){if(b==null || a==null)return;b.LeftExtend=a[0];b.RightExtend=a[1];b.TopExtend=a[2];b.BottomExtend=a[3];b.FrontExtend=a[4];b.BackExtend=a[5];}
void CaptureSensors(){sensorFrontOriginal=SensorExtents(sf);sensorRearOriginal=SensorExtents(sr);narrowSensors=false;}
void RestoreSensors(){SetSensorExtents(sf,sensorFrontOriginal);SetSensorExtents(sr,sensorRearOriginal);narrowSensors=false;}
string SensorBackupText(){if(sensorFrontOriginal==null || sensorRearOriginal==null)return "";var b=new StringBuilder();foreach(var a in new[]{sensorFrontOriginal,sensorRearOriginal})foreach(float v in a)b.Append(";").Append(v.ToString("R",System.Globalization.CultureInfo.InvariantCulture));return b.ToString();}
void RestoreSensorStorage(string data){var parts=data.Split(';');if(parts.Length!=13)return;var a=new float[6];var b=new float[6];for(int i=0;i<12;i++){float v;if(!float.TryParse(parts[i+1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v))return;if(i<6)a[i]=v;else b[i-6]=v;}SetSensorExtents(sf,a);SetSensorExtents(sr,b);}
float[] HullSensorExtents(IMySensorBlock b,float[] original){
 var grid=Me.CubeGrid;var lo=grid.Min;var hi=grid.Max;var m=b.WorldMatrix;var origin=b.GetPosition();
 var a=new float[6];
 var axes=new[]{m.Left,m.Right,m.Up,m.Down,m.Forward,m.Backward};
 for(int i=0;i<6;i++){
  double far=0;
  for(int k=0;k<8;k++){
   var p=new Vector3I((k&1)==0?lo.X:hi.X,(k&2)==0?lo.Y:hi.Y,(k&4)==0?lo.Z:hi.Z);
   far=Math.Max(far,Vector3D.Dot(grid.GridIntegerToWorld(p)-origin,axes[i]));
  }
  double needed=far+grid.GridSize*0.5+SensorHullMargin;
  if(needed>50)return null;
  a[i]=(float)Math.Max(0.1, i<4?needed:Math.Max(needed,original[i]));
 }
 return a;
}
bool SetDockEnvelope(bool narrow){
 if(!narrow){if(narrowSensors){RestoreSensors();Log("Sensor envelope WIDE");}return true;}
 if(narrowSensors)return true;
 var a=HullSensorExtents(sf,sensorFrontOriginal);var b=HullSensorExtents(sr,sensorRearOriginal);
 if(a==null || b==null)return false;
 SetSensorExtents(sf,a);SetSensorExtents(sr,b);narrowSensors=true;
 Log("Sensor envelope HULL: front L/R/T/B "+a[0].ToString("0.00")+"/"+a[1].ToString("0.00")+"/"+a[2].ToString("0.00")+"/"+a[3].ToString("0.00"));return true;
}
bool DockSensorOK(IMySensorBlock b){return narrowSensors?b.IsWorking && b.DetectPlayers && b.DetectAsteroids && b.DetectLargeShips && b.DetectSmallShips && b.DetectStations && b.DetectFriendly && b.DetectNeutral && b.DetectEnemy:WideSensor(b);}
string EnvelopeReport(){return (narrowSensors?"HULL":"WIDE")+"\nFRONT L/R/U/D: "+sf.LeftExtend.ToString("0.0")+"/"+sf.RightExtend.ToString("0.0")+"/"+sf.TopExtend.ToString("0.0")+"/"+sf.BottomExtend.ToString("0.0")+" m\nREAR L/R/U/D: "+sr.LeftExtend.ToString("0.0")+"/"+sr.RightExtend.ToString("0.0")+"/"+sr.TopExtend.ToString("0.0")+"/"+sr.BottomExtend.ToString("0.0")+" m";}

bool WideSensor(IMySensorBlock x){return x.IsWorking && x.LeftExtend>=5 && x.RightExtend>=5 && x.TopExtend>=5 && x.BottomExtend>=5 && x.FrontExtend>=5 && x.BackExtend>=1 && x.DetectAsteroids && x.DetectLargeShips && x.DetectSmallShips && x.DetectStations && x.DetectFriendly && x.DetectNeutral && x.DetectEnemy;}
// World-frame rotation vector, including the singular case at 180 degrees.
Vector3D RotationError(Vector3D f,Vector3D u,Vector3D r,Vector3D df,Vector3D du,Vector3D dr){
 Vector3D skew=(Vector3D.Cross(f,df)+Vector3D.Cross(u,du)+Vector3D.Cross(r,dr))*0.5;
 double sin=skew.Length(),cos=Math.Max(-1,Math.Min(1,(Vector3D.Dot(f,df)+Vector3D.Dot(u,du)+Vector3D.Dot(r,dr)-1)*0.5));
 double angle=Math.Atan2(sin,cos);
 if(sin>0.00001)return skew*(angle/sin);
 if(cos>=0)return Vector3D.Zero;
 Vector3D axis=f+df, b=u+du,c=r+dr;
 if(b.LengthSquared()>axis.LengthSquared())axis=b;
 if(c.LengthSquared()>axis.LengthSquared())axis=c;
 if(axis.LengthSquared()<0.000001)return Vector3D.Zero;
 axis=Vector3D.Normalize(axis);
 if(Vector3D.Dot(axis,skew)<0)axis=-axis;
 return axis*angle;
}
void ApproachTick(double dt){
 Vector3D vel=rc.GetShipVelocities().LinearVelocity;
 if(pam.Enabled){pam.TryRun("STOP");pam.Enabled=false;EndApproach("CONTROL CONFLICT: PAM enabled during NSS docking",false);return;}
 if(connecting && dock.Status==MyShipConnectorStatus.Connected){
  if(rc.IsUnderControl || pam.Enabled){EndApproach("Connection interrupted by pilot or PAM",false);return;}
  if(dock.Status==MyShipConnectorStatus.Connected){
   var other=dock.OtherConnector;
   if(other!=null){
    if(other.EntityId!=approachId || other.CubeGrid.EntityId!=approachGrid){dock.Disconnect();EndApproach("Wrong connector; disconnected",false);return;}
    servicePort=approachId;serviceGrid=approachGrid;EndApproach("Verified connection; UNLOAD available",true);serviceActive=handover!="HAND_BACK";return;
   }
  }
  if(clock-connectStart>2){dock.Disconnect();EndApproach("Connection verification timeout",false);}
  return;
 }
 string fault="";
 if(clock-dockSeen>0.75)fault="DDS stale";
 else if(dockSource!=approachSource || dockId!=approachId || dockGrid!=approachGrid)fault="DDS source changed";
 else if(Vector3D.Distance(dockPos,approachPort)>0.3 || Vector3D.Dot(dockForward,approachForward)<0.9999 || Vector3D.Dot(dockUp,approachUp)<0.9999)fault="Mothership moved or rotated";
 else if(rc.IsUnderControl)fault="Pilot took control";
 else if(pam.Enabled)fault="PAM enabled";
 else if(dock.Status!=MyShipConnectorStatus.Unconnected && !(fullDock && finalLeg && dock.Status==MyShipConnectorStatus.Connectable))fault="Connector status changed";
 else if(!rc.IsWorking || !dock.IsWorking || !front.IsWorking || !rear.IsWorking || !sf.IsWorking || !sr.IsWorking)fault="Required block offline";
 else if(rc.GetNaturalGravity().Length()>0.05)fault="Natural gravity detected";
 else if(clock-approachStart>(fullDock?480:240))fault="Approach timeout";
 else if(dt>0.5)fault="Update gap >0.5s";
 if(fault!=""){EndApproach(fault,false);return;}
 
 Vector3D f=dock.WorldMatrix.Forward,u=dock.WorldMatrix.Up,r=dock.WorldMatrix.Right;
 Vector3D df=-dockForward,du=dockUp,dr=Vector3D.Cross(df,du);
 double fDot=Vector3D.Dot(f,df),uDot=Vector3D.Dot(u,du);
 Vector3D rot=RotationError(f,u,r,df,du,dr);
 double angle=rot.Length();
 if(angle<angleBest-0.005){angleBest=angle;angleProgress=clock;}
 if(angle>angleBest+0.12 && clock-angleProgress>2){EndApproach("Angular divergence; gyro sign check",false);return;}
 if(angle>Math.PI/180.0 && clock-angleProgress>12){EndApproach("Angular alignment stalled",false);return;}
 if(angle<=Math.PI/180.0){angleBest=angle;angleProgress=clock;}
 Vector3D omega=LimitVector(rot*0.45-rc.GetShipVelocities().AngularVelocity*0.35,0.12);
 bool gyroOK=false;
 foreach(var g in gyros)if(g.IsWorking){gyroOK=true;var local=Vector3D.TransformNormal(-omega,MatrixD.Transpose(g.WorldMatrix));g.Pitch=(float)local.X;g.Yaw=(float)local.Y;g.Roll=(float)local.Z;g.GyroOverride=true;}
 if(!gyroOK){EndApproach("No working gyro",false);return;}
 Vector3D offset=dock.GetPosition()-dockPos;
 double axial=Vector3D.Dot(offset,dockForward);
 Vector3D side=offset-dockForward*axial;
 double lateral=side.Length();
 Vector3D error=dockPos+dockForward*HoldDistance-dock.GetPosition();double dist=error.Length();
 if(wideCapture && (!SixCamerasOK() || axial<WideMinAxial || lateral>WideMaxLateral+1)){EndApproach("PREALIGN outside verified envelope or camera offline",false);return;}
 if(axial<(fullDock && finalLeg?1.35:18.5) || axial>102 || lateral>(wideCapture?WideMaxLateral+1:11) || vel.Length()>(fullDock && finalLeg?0.9:2)){EndApproach("Outside approach envelope",false);return;}
 if(wideCapture && lateral<=0.25 && vel.Length()<0.08){wideCapture=false;lateralClear=-999;Log("PREALIGN COMPLETE axial="+F(axial)+" lateral="+F(lateral));}
 double angularSpeed=rc.GetShipVelocities().AngularVelocity.Length();
 double travelTol=Math.PI/180.0;
 double finalTol=0.5*Math.PI/180.0;
 bool aligned=angle<=travelTol && fDot>=Math.Cos(travelTol) && uDot>=Math.Cos(travelTol) && angularSpeed<0.005;
 if(fullDock && !finalLeg){
  double enterTol=0.85*Math.PI/180.0;
  bool enter=angle<=enterTol && fDot>=Math.Cos(enterTol) && uDot>=Math.Cos(enterTol) && angularSpeed<0.004;
  if(!aligned){coarseAligned=false;coarseAlignedSince=-1;}
  else if(!coarseAligned){
   if(!enter)coarseAlignedSince=-1;
   else {if(coarseAlignedSince<0)coarseAlignedSince=clock;if(clock-coarseAlignedSince>=0.25)coarseAligned=true;}
  }
  aligned=aligned && coarseAligned;
 }
 bool finalAligned=angle<=finalTol && fDot>=Math.Cos(finalTol) && uDot>=Math.Cos(finalTol) && angularSpeed<0.005;
 bool hostAllowed=finalAligned && axial>= (fullDock && finalLeg?1.35:18.5) && axial<=30 && lateral<= (fullDock && finalLeg?0.20:0.35);
 bool wantNarrow=fullDock && finalAligned && axial<=21 && lateral<=0.15 && (finalLeg || axial>=19.5);
 if(wantNarrow!=narrowSensors){
  if(!SetDockEnvelope(wantNarrow)){EndApproach("Hull exceeds sensor range",false);return;}
  envelopeChanged=clock;approachClear=-999;
 }
 if(!DockSensorOK(sf) || !DockSensorOK(sr)){EndApproach("Sensor detection configuration invalid",false);return;}
 if(clock-envelopeChanged<0.25){foreach(var t in thr)t.ThrustOverridePercentage=0;rc.DampenersOverride=true;return;}
 foreach(var sensor in new[]{sf,sr}){hits.Clear();sensor.DetectedEntities(hits);foreach(var h in hits){
  if(h.IsEmpty() || h.EntityId==Me.CubeGrid.EntityId)continue;
  if(h.EntityId==approachGrid && hostAllowed)continue;
  EndApproach("Sensor contact: "+h.Name,false);return;
 }}
 if(fullDock && finalLeg && (dock.Status==MyShipConnectorStatus.Connectable || handshakeStart>=0)){
  if(handshakeStart<0){handshakeStart=clock;handshakeNext=clock;Log("CONNECTABLE: stabilizing");}
  foreach(var t in thr)t.ThrustOverridePercentage=0;
  rc.DampenersOverride=true;boostStarted=-1;boostState="IDLE";velocityIntegral=Vector3D.Zero;
  var candidate=dock.OtherConnector;
  if(candidate!=null && (candidate.EntityId!=approachId || candidate.CubeGrid.EntityId!=approachGrid)){EndApproach("Wrong candidate connector",false);return;}
  bool ready=dock.Status==MyShipConnectorStatus.Connectable && finalAligned && lateral<=0.10 && axial<=4 && vel.Length()<=0.15;
  handshakeDetail="lat "+lateral.ToString("0.000")+" m axial "+axial.ToString("0.000")+" m speed "+vel.Length().ToString("0.000")+" m/s angle "+(angle*180/Math.PI).ToString("0.00")+" deg fwd "+(Math.Acos(Math.Max(-1,Math.Min(1,fDot)))*180/Math.PI).ToString("0.00")+" up "+(Math.Acos(Math.Max(-1,Math.Min(1,uDot)))*180/Math.PI).ToString("0.00")+" omega "+angularSpeed.ToString("0.000")+" rad/s";
  if(clock-handshakeStart>=5){EndApproach("Handshake timeout: "+handshakeDetail+" tries "+handshakeAttempts,false);return;}
  approachStatus=ready?"CONNECT / VERIFY":"CONNECT / SETTLE";
  if(ready && clock>=handshakeNext){
   foreach(var g in gyros){g.Pitch=0;g.Yaw=0;g.Roll=0;g.GyroOverride=false;}
   connecting=true;connectStart=clock;handshakeNext=clock+0.5;handshakeAttempts++;
   Log("CONNECT attempt "+handshakeAttempts+": "+handshakeDetail);dock.Connect();
  }
  if((++approachReport%10)==0){string hs="FW NSS 2.2.6-alpha1 / DOCK\n"+approachStatus+"\nCONNECT TRIES: "+handshakeAttempts+"\nCONNECT TIME: "+(clock-handshakeStart).ToString("0.0")+" / 5 s\n"+handshakeDetail+"\nCONNECTOR: "+dock.Status+"\nABORT to cancel";Echo(hs);Me.GetSurface(0).WriteText(hs);if(panel!=null)panel.WriteText(hs);}
  return;
 }
 if(fullDock && finalLeg && axial<=1.55){EndApproach("Final limit reached; connector not connectable",false);return;}
 // Full docking checkpoint is a staging volume, not a precision stop at 20m.
 bool checkpoint=fullDock && !finalLeg && finalAligned && Math.Abs(axial-20)<=0.35 && lateral<=0.15 && vel.Length()<0.02;
 bool stable=fullDock && !finalLeg?checkpoint:finalAligned && dist<0.10 && vel.Length()<0.02;
 Vector3D desired=Vector3D.Zero;string stage="ALIGN";
 if(aligned){
  Vector3D move=Vector3D.Zero;
  // Coarse lateral alignment, then a narrow combined approach corridor.
  double axialError=Math.Abs(axial-HoldDistance);
  double fineTolerance=fullDock?(axial>20?0.25:axial>5?0.15:axial>2?0.08:0.05):0.055;
  double corridor=fullDock && finalLeg?Math.Min(0.19,fineTolerance+(thrustStage=="APPROACH"?0.03:0)): (thrustStage=="APPROACH"?0.35:(fullDock && thrustStage=="LATERAL"?0.20:0.25));
  if(wideCapture){
   stage="LATERAL";move=-side;
   if(lateral>0.25){
    Vector3D dir=Vector3D.Normalize(move);string check=WideScan(dir,vel.Length());
    if(check!="" && check!="WAIT"){EndApproach(check,false);return;}
    if(check=="WAIT"){foreach(var t in thr)t.ThrustOverridePercentage=0;rc.DampenersOverride=true;boostStarted=-1;velocityIntegral=Vector3D.Zero;approachStatus="PREALIGN WAIT SCAN";return;}
    desired=LimitVector(move*0.30,0.5);
   }else {stage="SETTLING";desired=Vector3D.Zero;}
  }
  else if(checkpoint){stage="SETTLING";}
  else if(lateral>0.055 && (lateral>corridor || (!fullDock && axialError<=0.20) || (fullDock && !finalLeg && axialError<=0.20 && lateral>0.15))){
   stage="LATERAL";
   if(!DockSensorOK(sf) || !DockSensorOK(sr)){EndApproach("Lateral correction needs 5m side/top/bottom sensor extents and detection enabled",false);return;}
   move=-side;desired=LimitVector(move*0.30,0.25);
  }else if(Math.Abs(axial-HoldDistance)>0.045){
   stage="APPROACH";move=dockForward*(HoldDistance-axial);
   Vector3D dir=Vector3D.Normalize(move);
   IMyCameraBlock cam=Vector3D.Dot(front.WorldMatrix.Forward,dir)>Vector3D.Dot(rear.WorldMatrix.Forward,dir)?front:rear;
   if(Vector3D.Dot(cam.WorldMatrix.Forward,dir)<0.97){EndApproach("Axial travel outside camera cone",false);return;}
   double scanDistance=fullDock && finalLeg?Math.Min(move.Length()+1.5,Math.Max(2,axial+1)):Math.Min(move.Length()+3,Math.Max(5,axial-12));
   Vector3D scanTarget=cam.GetPosition()+dir*scanDistance;
   if(cam.CanScan(scanTarget)){
    var hit=cam.Raycast(scanTarget);
    if(!hit.IsEmpty()){
     bool portHit=false;
     if(hostAllowed && fullDock && finalLeg && hit.EntityId==approachGrid && hit.HitPosition.HasValue){
      Vector3D rel=hit.HitPosition.Value-dockPos;double a=Vector3D.Dot(rel,dockForward);
      portHit=Math.Abs(a)<=1.5 && (rel-dockForward*a).Length()<=1.5;
     }
     if(!portHit){EndApproach("Ray obstacle: "+hit.Name,false);return;}
    }
    approachClear=clock;approachClearDir=dir;
   }
   if(clock-approachClear<0.5 && Vector3D.Dot(dir,approachClearDir)>0.995){
    desired=LimitVector(move*0.30,0.8);
    if(lateral>(fullDock && finalLeg?0.035:0.055)){
     if(!DockSensorOK(sf) || !DockSensorOK(sr)){EndApproach("Combined travel needs wide sensors",false);return;}
     desired+=LimitVector(-side*0.30,0.10);
    }
    desired=LimitVector(desired,fullDock && finalLeg?(axial<=5?(axial<=2.5?0.10:0.25):0.50):0.8);
   }
   else stage="WAIT SCAN";
  }else stage=finalAligned?"SETTLING":"FINE ALIGN";
 }else {approachClear=-999;lateralClear=-999;}
 if(stage=="FINE ALIGN"){
  if(fineAlignSince<0)fineAlignSince=clock;
  if(clock-fineAlignSince>20){EndApproach("Fine alignment stalled (>0.5 deg or angular motion)",false);return;}
 }else fineAlignSince=-1;
 if(stable){if(alignedSince<0)alignedSince=clock;if(clock-alignedSince>=5){
  if(fullDock && !finalLeg){finalLeg=true;alignedSince=-1;approachClear=-999;thrustStage="";boostAttempts=0;Log("20m checkpoint; final approach");desired=Vector3D.Zero;stage="FINAL START";}
  else stage="READY MANUAL";
 }}else alignedSince=-1;
 // Preserve attitude/position until explicit RELEASE. Native dampeners only
 // when no thrust override is needed; do not compete with the velocity loop.
 double mass=rc.CalculateShipMass().PhysicalMass;
 if(stage!=thrustStage){velocityIntegral=Vector3D.Zero;motionBest=double.MaxValue;motionProgress=clock;thrustStage=stage;boostNext=clock;boostStarted=-1;if(stage=="LATERAL" || stage=="APPROACH")boostAttempts=0;}
 bool travelling=stage=="LATERAL" || stage=="APPROACH";
 Vector3D velocityError=desired-vel;
 if(travelling && dt>0 && dt<=0.5)velocityIntegral=LimitVector(velocityIntegral+velocityError*dt,0.8);
 else velocityIntegral=Vector3D.Zero;
 double remaining=stage=="LATERAL"?lateral:dist;
 double tolerance=stage=="LATERAL"?(fullDock?(finalLeg?(axial>5?0.15:axial>2?0.08:0.05):0.15):0.055):0.045;
 double margin=Math.Max(0,remaining-tolerance);
 double along=desired.Length()>0.001?Vector3D.Dot(vel,Vector3D.Normalize(desired)):0;
 Vector3D direction=desired.Length()>0.001?Vector3D.Normalize(desired):Vector3D.Zero;
 double accelCap=0.55;
 double brakeAccel=0;
 if(travelling && mass>0){
  // Conservative projected braking capability, same-grid working thrusters.
  foreach(var t in thr)if(t.IsWorking)brakeAccel+=Math.Max(0,Vector3D.Dot(t.WorldMatrix.Backward,-direction))*t.MaxEffectiveThrust/mass;
  brakeAccel=Math.Min(0.55,brakeAccel*0.8);
 }
 boostState="NORMAL";
 // Sustained breakaway ramp. Never boost without a valid travel stage.
 double targetSpeed=desired.Length();
 double stopSpeed=Math.Sqrt(2*brakeAccel*margin*0.65);
 double speedLimit=Math.Min(targetSpeed+0.06,stopSpeed);
 double releaseSpeed=Math.Min(0.06,Math.Max(0.008,targetSpeed*0.60));
 string boostGate=!travelling?"NOT TRAVELLING":targetSpeed<=0.010?"LOW CMD SPEED":margin<=0.002?"LOW STOP MARGIN":vel.Length()>=0.12?"MOVING":along>=releaseSpeed?"RELEASE SPEED":along<=-0.04?"REVERSE MOTION":brakeAccel<0.20?"LOW BRAKE CAP":speedLimit<=along+0.005?"STOP SPEED LIMIT":"ELIGIBLE";
 bool canBoost=boostGate=="ELIGIBLE";
 Vector3D force=LimitVector(velocityError*1.8+velocityIntegral*0.6,accelCap)*mass;
 if(boostStarted>=0 && (!canBoost || clock-boostStarted>=3.0)){
  if(along>=releaseSpeed && releaseSpeed>0){Log("BREAKAWAY speed "+along.ToString("0.000")+" peak kN "+(breakawayForce/1000).ToString("0.0"));}
  boostStarted=-1;boostNext=clock+0.25;velocityIntegral=Vector3D.Zero;
  force=LimitVector(velocityError*1.8,accelCap)*mass;
 }
 if(canBoost && boostStarted<0 && clock>=boostNext && boostAttempts<MaxBoostAttempts){
  boostStarted=clock;boostAttempts++;velocityIntegral=Vector3D.Zero;
  Log("SUSTAIN START "+stage+" attempt "+boostAttempts);
 }
 if(canBoost && boostStarted>=0){
  // Compute available acceleration along the requested vector without
  // saturating one axis and distorting the commanded direction.
  double availableAccel=double.MaxValue;
  foreach(var axis in new[]{rc.WorldMatrix.Right,rc.WorldMatrix.Left,rc.WorldMatrix.Up,rc.WorldMatrix.Down,rc.WorldMatrix.Forward,rc.WorldMatrix.Backward}){
   double component=Vector3D.Dot(direction,axis);
   if(component<0.001)continue;
   double capacity=0;
   foreach(var t in thr)if(t.IsWorking && Vector3D.Dot(t.WorldMatrix.Backward,axis)>0.999)capacity+=t.MaxEffectiveThrust;
   availableAccel=Math.Min(availableAccel,capacity/(mass*component));
  }
  double ramp=Math.Min(1,Math.Max(0,(clock-boostStarted)/1.5));
  double boostAccel=Math.Min(availableAccel,0.8+Math.Max(0,availableAccel-0.8)*ramp);
  // One-update velocity guard, conservative stopping-distance guard.
  boostAccel=Math.Min(boostAccel,Math.Max(0,speedLimit-along)/Math.Max(0.025,dt));
  force=direction*(boostAccel*mass);velocityIntegral=Vector3D.Zero;
  boostState="SUSTAIN "+(ramp*100).ToString("0")+"%";
  breakawayForce=Math.Max(breakawayForce,force.Length());
 }
 // Enforce braking if the measured velocity exceeds the safe travel speed.
 if(travelling && (along>speedLimit+0.02 || vel.Length()>Math.Max(0.32,targetSpeed+0.12))){
  boostStarted=-1;boostNext=clock+0.25;boostState="BRAKE";velocityIntegral=Vector3D.Zero;
  Vector3D safeDesired=LimitVector(desired,stopSpeed);
  force=LimitVector((safeDesired-vel)*2.5,0.55)*mass;
 }
 // Keep the native dampeners out of the velocity loop throughout DOCK20.
 rc.DampenersOverride=false;
 Vector3D actual=Vector3D.Zero, requested=Vector3D.Zero;
 double maxOverride=0; int activeThrust=0;
 foreach(var t in thr){
  if(!t.IsWorking){t.ThrustOverridePercentage=0;continue;}
  Vector3D axis=t.WorldMatrix.Backward;
  actual+=axis*t.CurrentThrust;
  double demand=Math.Max(0,Vector3D.Dot(force,axis)),available=0;
  foreach(var other in thr)if(other.IsWorking && Vector3D.Dot(other.WorldMatrix.Backward,axis)>0.999)available+=other.MaxEffectiveThrust;
  double fraction=available>0?Math.Min(boostState.StartsWith("SUSTAIN")?1.0:0.8,demand/available):0;
  t.ThrustOverridePercentage=(float)fraction;
  requested+=axis*(fraction*t.MaxEffectiveThrust);
  if(fraction>0.0001)activeThrust++;
  maxOverride=Math.Max(maxOverride,fraction);
 }
 if(travelling){
  double progressStep=Math.Min(0.02,Math.Max(0.002,margin*0.15));
  if(remaining<motionBest-progressStep){motionBest=remaining;motionProgress=clock;}
  // Permit pending recovery attempts, but never extend a stalled stage indefinitely.
  double stallLimit=(canBoost && boostAttempts<MaxBoostAttempts)?45:15;
  if(clock-motionProgress>stallLimit && remaining>tolerance){
   EndApproach("Thrust stalled: "+stage+" req "+(requested.Length()/1000).ToString("0.0")+" kN actual "+(actual.Length()/1000).ToString("0.0")+" kN; speed "+along.ToString("0.000")+" m/s",false);return;
  }
 }
 string displayStage=wideCapture && stage=="LATERAL"?"PREALIGN":stage; if(displayStage!=approachStatus){approachStatus=displayStage;Log("DOCK20 "+displayStage);}
 if((++approachReport%10)==0){
  string report="FW NSS 2.2.6-alpha1 / "+DockMode()+"\n"+approachStatus+"\nPORT DIST: "+offset.Length().ToString("0.00")+" m\nTARGET ERROR: "+dist.ToString("0.000")+" m\nAXIAL: "+axial.ToString("0.000")+" m\nLATERAL: "+lateral.ToString("0.000")+" m\nFORWARD ERR: "+(Math.Acos(Math.Max(-1,Math.Min(1,fDot)))*180/Math.PI).ToString("0.00")+" deg\nUP ERR: "+(Math.Acos(Math.Max(-1,Math.Min(1,uDot)))*180/Math.PI).ToString("0.00")+" deg\nTOTAL ANG ERR: "+(angle*180/Math.PI).ToString("0.00")+" deg\nANG SPEED: "+rc.GetShipVelocities().AngularVelocity.Length().ToString("0.000")+" rad/s\nSPEED: "+vel.Length().ToString("0.000")+" m/s\nSTABLE: "+(alignedSince<0?0:clock-alignedSince).ToString("0.0")+" s\nCMD SPEED: "+desired.Length().ToString("0.000")+" m/s\nALONG SPEED: "+along.ToString("0.000")+" m/s\nREQ FORCE: "+(requested.Length()/1000).ToString("0.00")+" kN\nACT FORCE: "+(actual.Length()/1000).ToString("0.00")+" kN\nBOOST: "+boostState+"\nBOOST PEAK CMD: "+(breakawayForce/1000).ToString("0.0")+" kN\nBOOST GATE: "+boostGate+"\nCHECKPOINT: "+(finalLeg?"PASSED":checkpoint?"SETTLING":"PENDING")+"\nBOOST MARGIN: "+margin.ToString("0.000")+" m\nBOOST ATTEMPTS: "+boostAttempts+" / "+MaxBoostAttempts+"\nBRAKE CAP: "+brakeAccel.ToString("0.00")+" m/s2\nMAX OVERRIDE: "+(maxOverride*100).ToString("0.0")+" % / "+activeThrust+" thr\nDAMPENERS: "+(rc.DampenersOverride?"ON":"OFF")+"\nPAMDOCK: "+handover+"\nRELEASE when ready / ABORT";
  Echo(report);var lcd=Me.GetSurface(0);lcd.ContentType=ContentType.TEXT_AND_IMAGE;lcd.WriteText(report);if(panel!=null)panel.WriteText(report);
 }
}
double angleBest=double.MaxValue,angleProgress,fineAlignSince=-1;
double approachClear=-999;
Vector3D approachClearDir;
int approachReport;

Vector3D velocityIntegral;
string thrustStage="";
double motionBest,motionProgress;

const int MaxBoostAttempts=12;
int boostAttempts;
double boostNext,boostStarted=-1,breakawayForce;
string boostState="IDLE";

// Only Stone is automatically transferred, to an explicitly named host cargo.
bool serviceActive;
List<IMyCargoContainer> serviceCargo=new List<IMyCargoContainer>();
List<IMyTerminalBlock> serviceBlocks=new List<IMyTerminalBlock>();
List<MyInventoryItem> serviceItems=new List<MyInventoryItem>();
void ServiceTick(){
 var other=dock.OtherConnector;
 if(dock.Status!=MyShipConnectorStatus.Connected || other==null || other.EntityId!=servicePort || other.CubeGrid.EntityId!=serviceGrid){serviceActive=false;last="Service stopped: connection changed";return;}
 serviceCargo.Clear();GridTerminalSystem.GetBlocksOfType(serviceCargo,b=>b.CubeGrid.EntityId==serviceGrid && b.CustomName=="FW-Dock-Cargo");
 if(serviceCargo.Count!=1){serviceActive=false;last="DOCKED: name one host cargo FW-Dock-Cargo; run UNLOAD";return;}
 var dest=serviceCargo[0].GetInventory(0);
 serviceBlocks.Clear();GridTerminalSystem.GetBlocksOfType(serviceBlocks,b=>b.CubeGrid==Me.CubeGrid && (b is IMyCargoContainer || b is IMyShipDrill || b is IMyShipConnector));
 foreach(var b in serviceBlocks)for(int i=0;i<b.InventoryCount;i++){
  var inv=b.GetInventory(i);serviceItems.Clear();inv.GetItems(serviceItems);
  foreach(var item in serviceItems)if(item.Type.Equals(MyItemType.MakeOre("Stone"))){
   if(!inv.TransferItemTo(dest,item)){serviceActive=false;last="UNLOAD blocked: cargo full or conveyor route unavailable";}
   else last="UNLOAD: transferring Stone";
   return;
  }
 }
 serviceActive=false;last="DOCKED: Stone unloaded";Log(last);
}

// Experimental PAM integration. Opt-in, never automatically retry a failed handover.
bool pamDockEnabled;
string handover="IDLE", handoverNote="Enable with PAMDOCK ON";
double handoverSince, handoverStable=-1;
long handPort, handGrid, handSource;
Vector3D handPose, handForward, handUp;
bool handGuard;
const double HandMinAxial=25, HandBaseAxial=50, HandMaxAxial=70, HandMaxLateral=10;
const double HandMaxEntrySpeed=6, HandStableSpeed=0.08, HandMaxStopTime=25;
double handBrakeAccel, handStopEstimate;
double handWaitSince=-1, handWaitLog=-999;
long handWaitPort, handWaitGrid, handWaitSource;
Vector3D handWaitPose, handWaitForward, handWaitUp;
void ClearHandWait(){handWaitSince=-1;handWaitPort=0;handWaitLog=-999;}
bool HandWaitSensorsClear(){
 if(!WideSensor(sf) || !WideSensor(sr) || !sf.DetectPlayers || !sr.DetectPlayers)return false;
 foreach(var sensor in new[]{sf,sr}){hits.Clear();sensor.DetectedEntities(hits);foreach(var hit in hits)if(!hit.IsEmpty() && hit.EntityId!=Me.CubeGrid.EntityId)return false;}
 return true;
}
// Estimate stopping travel using current free-flight mass and directional effective thrust.
// Conservative engineering estimate, not a guarantee of collision-free motion.
double HandStopEstimate(Vector3D velocity){
 double speed=velocity.Length();
 double mass=rc.CalculateShipMass().PhysicalMass;
 if(speed<HandStableSpeed){handBrakeAccel=0;return 0;}
 double force=0;Vector3D dir=velocity/speed;
 foreach(var t in thr)if(t.IsWorking)force+=Math.Max(0,Vector3D.Dot(t.WorldMatrix.Backward,-dir))*t.MaxEffectiveThrust;
 handBrakeAccel=mass>0?Math.Min(0.55,force/mass*Derate*Math.Max(0.05,Math.Min(1,learned))):0;
 if(handBrakeAccel<=0.01)return 10000;
 return speed*0.5+speed*speed/(2*handBrakeAccel)+2;
}
string HandMetrics(){
 if(rc==null || dock==null)return "blocks missing";
 Vector3D offset=dock.GetPosition()-dockPos;
 double axial=Vector3D.Dot(offset,dockForward);
 return "axial="+F(axial)+" lateral="+F((offset-dockForward*axial).Length())+" dist="+F(offset.Length())+" speed="+F(rc.GetShipSpeed())+" angular="+F(rc.GetShipVelocities().AngularVelocity.Length())+" mass="+F(rc.CalculateShipMass().PhysicalMass)+" gravity="+F(rc.GetNaturalGravity().Length())+" ddsAge="+F(clock-dockSeen)+" port="+dockId+" accelEst="+F(handBrakeAccel)+" stopEst="+F(handStopEstimate);
}
string HandPoseFault(){
 if(clock-dockSeen>0.75)return "DDS stale";
 if(dockId!=handPort || dockGrid!=handGrid || dockSource!=handSource)return "DDS identity changed";
 if(!ValidAxes())return "DDS axes invalid";
 if(Vector3D.Distance(handPose,dockPos)>0.3 || Vector3D.Dot(handForward,dockForward)<0.9999 || Vector3D.Dot(handUp,dockUp)<0.9999)return "DDS pose moved or rotated";
 if(!rc.IsWorking || !dock.IsWorking || !front.IsWorking || !rear.IsWorking || !sf.IsWorking || !sr.IsWorking)return "Required block offline";
 if(rc.GetNaturalGravity().Length()>0.05)return "Natural gravity outside limit";
 if(dock.Status!=MyShipConnectorStatus.Unconnected)return "Unexpected connector status during braking";
 Vector3D offset=dock.GetPosition()-dockPos;
 double axial=Vector3D.Dot(offset,dockForward), lateral=(offset-dockForward*axial).Length();
 if(axial<HandMinAxial)return "Axial below 25m";
 if(axial>HandMaxAxial+5)return "Axial above 75m";
 if(lateral>HandMaxLateral)return "Lateral above 10m";
 return "";
}
void HandoverFail(string why){
 Log("PAMDOCK FAIL DATA: "+why+"; "+HandMetrics());
 pamDockEnabled=false;ClearHandWait();handover="FAILED";handoverNote=why;last="PAMDOCK: "+why;
 if(pam.Enabled){bool stopped=pam.TryRun("STOP");Log("PAMDOCK SAFETY STOP result="+stopped);}
 pam.Enabled=false;serviceActive=false;rc.SetAutoPilotEnabled(false);
 foreach(var d in drills)d.Enabled=false;
 foreach(var t in thr)t.ThrustOverridePercentage=0;
 foreach(var g in gyros){g.Pitch=0;g.Yaw=0;g.Roll=0;g.GyroOverride=false;}
 rc.DampenersOverride=true;mode="MONITOR";Log(last);Persist();
}
bool HandoverTick(string cmd){
 if(cmd=="PAMDOCK ON" && handover!="FAILED" && !locked){ClearHandWait();pamDockEnabled=true;handoverNote="Watching return";Log("PAMDOCK enabled");}
 if(cmd=="PAMDOCK OFF"){
  pamDockEnabled=false;ClearHandWait();
  if(handover=="STOPPING" || handover=="HAND_BACK")HandoverFail("Operator cancelled");
 }
 if(cmd=="PAMDOCK RESET" && handover=="FAILED"){
  if(!locked && !approachActive && !pam.Enabled && !rc.IsUnderControl && rc.GetShipSpeed()<0.08 && rc.GetShipVelocities().AngularVelocity.Length()<0.005){handover="IDLE";pamDockEnabled=false;mode="MONITOR";handoverNote="Manual recovery; PAM remains OFF";last="PAMDOCK RESET accepted";Log(last);Persist();}
  else {last="PAMDOCK RESET denied: stop ship, turn PAM OFF and release pilot/lock";Log(last);}
 }
 if(cmd=="PAMDOCK RECOVER" && handover=="FAILED"){
  fullDock=true;finalLeg=false;
  string reject=ApproachReject();
  if(locked || rc.GetShipSpeed()>=HandStableSpeed || rc.GetShipVelocities().AngularVelocity.Length()>=0.005 || reject!=""){
   last="PAMDOCK RECOVER rejected: "+(reject!=""?reject:"stationary/unlocked required");Log(last);return true;
  }
  handPort=dockId;handGrid=dockGrid;handSource=dockSource;handPose=dockPos;handForward=dockForward;handUp=dockUp;
  handGuard=true;pamDockEnabled=true;handover="DOCKING";handoverNote="Operator requested verified recovery";
  Log("PAMDOCK RECOVER: "+HandMetrics());StartApproach(true);
  if(!approachActive)HandoverFail("Recovery DOCK rejected: "+last);
  return true;
 }
 if(handover=="FAILED"){
  if(cmd=="DOCK" || cmd=="DOCK20" || cmd=="RESUME") {last="PAMDOCK RESET required before manual DOCK; PAM OFF";Log(last);}
  Report(rc.GetShipSpeed(),0,"PAMDOCK FAILED");return true;
 }
 if(handover=="STOPPING" || handover=="HAND_BACK"){
  if(cmd=="ABORT" || cmd=="STOP" || cmd=="BRAKE" || cmd=="MONITOR" || cmd=="RESET" || cmd=="REFRESH"){HandoverFail("Operator cancelled");return true;}
  if(rc.IsUnderControl || pam.Enabled || locked){HandoverFail("Control conflict");return true;}
 }
 if(handover=="HAND_BACK"){
  var other=dock.OtherConnector;
  if(dock.Status!=MyShipConnectorStatus.Connected || other==null || other.EntityId!=handPort || other.CubeGrid.EntityId!=handGrid){HandoverFail("Connection lost before PAM restart");return true;}
  if(clock-handoverSince<1){Report(0,0,"PAMDOCK VERIFY");return true;}
  serviceActive=false;pam.Enabled=true;
  bool ok=pam.TryRun("CONT");
  if(!ok){HandoverFail("PAM CONT rejected; resume manually");return true;}
  handover="IDLE";handoverNote="CONT accepted; verify PAM service/next departure";mode=handGuard?"GUARD":"MONITOR";Log("PAMDOCK: CONT accepted at verified port");Persist();return false;
 }
 if(handover=="STOPPING"){
  if(clock-handoverSince>HandMaxStopTime){HandoverFail("Braking/stabilization timeout (25s)");return true;}
  string fault=HandPoseFault();if(fault!=""){HandoverFail(fault);return true;}
  // PAM is disabled. The physics engine, not a second override controller, brakes the ship.
  rc.SetAutoPilotEnabled(false);rc.DampenersOverride=true;
  foreach(var t in thr)if(t.ThrustOverridePercentage>0.0001f){HandoverFail("Unexpected thrust override during braking");return true;}
  foreach(var g in gyros)if(g.GyroOverride){HandoverFail("Unexpected gyro override during braking");return true;}
  double speed=rc.GetShipSpeed();
  if(speed<HandStableSpeed && rc.GetShipVelocities().AngularVelocity.Length()<0.005){
   if(handoverStable<0){handoverStable=clock;handoverNote="Stabilizing for 1s";Log("PAMDOCK STABILIZING: "+HandMetrics());}
  }else {if(handoverStable>=0)Log("PAMDOCK stability lost: "+HandMetrics());handoverStable=-1;handoverNote="Braking under dampeners";}
  if(handoverStable>=0 && clock-handoverStable>=1){
   Log("PAMDOCK STABLE / DOCK: "+HandMetrics());handover="DOCKING";StartApproach(true);
   if(!approachActive)HandoverFail("DOCK rejected: "+last);
   return true;
  }
  Report(speed,handStopEstimate,handoverStable<0?"PAMDOCK BRAKING":"PAMDOCK STABILIZING");return true;
 }
 if(!pamDockEnabled || locked || (mode!="GUARD" && mode!="MONITOR") || !pam.IsWorking || !pamAware || rc.IsUnderControl || dock.Status!=MyShipConnectorStatus.Unconnected)return false;
 string st=ReadPamState().ToUpperInvariant();
 bool returnArea=Prefix(st,"FLYING TO DOCK AREA");
 bool lateApproach=handWaitSince>=0 && (Prefix(st,"APPROACHING DOCK") || Prefix(st,"DOCKING") || Prefix(st,"ALIGNING") || Prefix(st,"RETRY DOCKING"));
 if(!returnArea && !lateApproach){if(handWaitSince>=0){HandoverFail("PAM state changed during deferred admission: "+st);return true;}return false;}
 if(clock-dockSeen>0.75 || dockId==0 || dockGrid==0 || dockGrid==Me.CubeGrid.EntityId || !ValidAxes()){
  if(handWaitSince>=0){ClearHandWait();HandoverFail("DDS invalid during deferred admission");return true;}
  handoverNote="Waiting for valid DDS";return false;
 }
 Vector3D off=dock.GetPosition()-dockPos;
 double axial=Vector3D.Dot(off,dockForward), lateral=(off-dockForward*axial).Length();
 // Preserve the original return-zone trigger at 50m for ordinary approaches.
 // At higher speed, request ownership earlier if aligned with the corridor.
 if(handWaitSince<0 && (axial>HandMaxAxial || off.Length()>75))return false;
 Vector3D velocity=rc.GetShipVelocities().LinearVelocity;
 double entrySpeed=velocity.Length(), closing=-Vector3D.Dot(velocity,dockForward);
 handStopEstimate=HandStopEstimate(velocity);
 double trigger=HandBaseAxial;
 if(entrySpeed>3 && closing>0 && lateral<=8)trigger=Math.Min(HandMaxAxial,HandBaseAxial+Math.Max(0,handStopEstimate-15));
 bool baseZone=axial<=HandBaseAxial && off.Length()<=55;
 bool earlyZone=axial>HandBaseAxial && axial<=trigger && lateral<=8 && closing>0;
 if(!baseZone && !earlyZone && handWaitSince<0)return false;
 // Pre-stop metrics are logged at the exact decision, not at the next periodic sample.
 string admissionFault="";
 if(handWaitSince>=0 && (handWaitPort!=dockId || handWaitGrid!=dockGrid || handWaitSource!=dockSource || Vector3D.Distance(handWaitPose,dockPos)>0.3 || Vector3D.Dot(handWaitForward,dockForward)<0.9999 || Vector3D.Dot(handWaitUp,dockUp)<0.9999))admissionFault="Deferred port identity or pose changed";
 else if(!rc.IsWorking || !dock.IsWorking || !front.IsWorking || !rear.IsWorking || !sf.IsWorking || !sr.IsWorking)admissionFault="Required block offline";
 else if(axial<HandMinAxial)admissionFault="Entry axial below 25m";
 else if(axial>HandMaxAxial || off.Length()>75)admissionFault="Entry outside approach range";
 else if(lateral>HandMaxLateral)admissionFault="Entry lateral above 10m";
 else if(rc.GetNaturalGravity().Length()>0.05)admissionFault="Entry natural gravity outside limit";
 else if(entrySpeed>HandMaxEntrySpeed)admissionFault="Entry speed above 6m/s";
 else if(entrySpeed>=HandStableSpeed && handBrakeAccel<=0.01)admissionFault="No estimated braking capacity";
 else if(entrySpeed>=HandStableSpeed){
  Vector3D predicted=off+velocity/entrySpeed*handStopEstimate;
  double endAxial=Vector3D.Dot(predicted,dockForward);
  double endLateral=(predicted-dockForward*endAxial).Length();
  if(endAxial<HandMinAxial || endAxial>HandMaxAxial+5)admissionFault="Predicted stop outside axial corridor: "+F(endAxial);
  else if(endLateral>HandMaxLateral)admissionFault="Predicted stop outside lateral corridor: "+F(endLateral);
 }
 // Validate before acquiring control. Only lateral errors may be deferred, and
 // only while PAM is still on its return waypoint and moving toward the corridor.
 double predictedAxial=axial, predictedLateral=lateral;
 if(entrySpeed>=HandStableSpeed){Vector3D predicted=off+velocity/entrySpeed*handStopEstimate;predictedAxial=Vector3D.Dot(predicted,dockForward);predictedLateral=(predicted-dockForward*predictedAxial).Length();}
 bool lateralFault=admissionFault=="Entry lateral above 10m" || admissionFault.StartsWith("Predicted stop outside lateral corridor");
 Vector3D side=off-dockForward*axial;
 double sideClosing=lateral>0.001?-Vector3D.Dot(velocity,side/lateral):0;
 bool mayWait=lateralFault && returnArea && !lateApproach && axial>=35 && predictedAxial>=32 && predictedAxial<=75
  && lateral<=25 && off.Length()<=65 && entrySpeed>=HandStableSpeed && entrySpeed<=HandMaxEntrySpeed && handBrakeAccel>0.01
  && rc.GetNaturalGravity().Length()<=0.05 && sideClosing>0.15 && HandWaitSensorsClear()
  && (handWaitSince<0 || (handWaitPort==dockId && clock-handWaitSince<15));
 if(mayWait){
  if(handWaitSince<0){handWaitSince=clock;handWaitPort=dockId;handWaitGrid=dockGrid;handWaitSource=dockSource;handWaitPose=dockPos;handWaitForward=dockForward;handWaitUp=dockUp;}
  handoverNote="WAIT CORRIDOR: PAM owns flight";
  if(clock-handWaitLog>=2){Log("PAMDOCK DEFER: "+admissionFault+"; "+HandMetrics()+" sideClosing="+F(sideClosing)+" predictedAxial="+F(predictedAxial)+" predictedLateral="+F(predictedLateral));handWaitLog=clock;}
  return false;
 }
 ClearHandWait();
 if(admissionFault!=""){
  // This is a safety stop, not an accepted transfer. Never start docking here.
  Log("PAMDOCK PRECHECK REJECT: "+admissionFault+"; "+HandMetrics());
  HandoverFail("Precheck safety stop: "+admissionFault);return true;
 }
 Log("PAMDOCK REQUEST: "+HandMetrics()+" trigger="+F(trigger)+" closing="+F(closing));
 handGuard=mode=="GUARD";handPort=dockId;handGrid=dockGrid;handSource=dockSource;handPose=dockPos;handForward=dockForward;handUp=dockUp;
 handover="STOPPING";handoverSince=clock;handoverStable=-1;Persist();
 bool stopped=pam.TryRun("STOP");pam.Enabled=false;rc.SetAutoPilotEnabled(false);
 foreach(var t in thr)t.ThrustOverridePercentage=0;
 foreach(var g in gyros){g.Pitch=0;g.Yaw=0;g.Roll=0;g.GyroOverride=false;}
 foreach(var d in drills)d.Enabled=false;
 rc.DampenersOverride=true;serviceActive=false;
 Log("PAMDOCK STOP result="+stopped+" pamEnabled="+pam.Enabled+"; "+HandMetrics());
 if(!stopped){HandoverFail("PAM STOP TryRun returned false");return true;}
 if(pam.Enabled){HandoverFail("PAM disable failed");return true;}
 handoverNote="Braking under dampeners; waiting for stable ship";Log("PAMDOCK: STOP / exclusive control; braking");return true;
}

// Read-only flight recorder. Safety recovery data is stored separately in the same Storage string.
const int RecCapacity=300, RecEventCapacity=100;
const string RecHeader="FWREC1\n", RecBegin="--- FW-NSS RECORDER BEGIN ---", RecEnd="--- FW-NSS RECORDER END ---";
Queue<string> recSamples=new Queue<string>(), recEvents=new Queue<string>();
bool recEnabled=true;
string recoveryStorage="", recKey="", recError="", recSavedTail="ON\n";
double recNext=-1, recPamNext=-1;
string recPam="UNKNOWN";
string F(double n){return n.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture);}
string RV(Vector3D v){return F(v.X)+","+F(v.Y)+","+F(v.Z);}
string RT(string s){return (s??"").Replace("\r"," ").Replace("\n"," ").Replace("|","/");}
string RecTime(){return DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ",System.Globalization.CultureInfo.InvariantCulture)+" t="+F(clock);}
void RecPush(Queue<string> q,string s,int limit){while(q.Count>=limit)q.Dequeue();q.Enqueue(s);}
Dictionary<string,double> recNoiseAt=new Dictionary<string,double>();
Dictionary<string,int> recNoiseCount=new Dictionary<string,int>();
void RecEvent(string s){
 if(!recEnabled)return;
 string key="";
 if(s=="DOCK20 ALIGN" || s=="DOCK20 LATERAL")key=s;
 else if(s.StartsWith("SUSTAIN START LATERAL"))key="SUSTAIN LATERAL";
 else if(s.StartsWith("BREAKAWAY speed"))key="BREAKAWAY";
 else if(s.StartsWith("GUARD: ") && s.EndsWith(" - ALERT ONLY"))key=s;
 if(key!=""){
  double at;int count;recNoiseCount.TryGetValue(key,out count);
  if(recNoiseAt.TryGetValue(key,out at) && clock-at<2){recNoiseCount[key]=count+1;return;}
  if(count>0)s+=" [suppressed repeats="+count+"]";
  recNoiseAt[key]=clock;recNoiseCount[key]=0;
 }
 RecPush(recEvents,RecTime()+" | "+RT(s),RecEventCapacity);
}
void RecLoad(){
 recoveryStorage=Storage;
 if(!Storage.StartsWith(RecHeader))return;
 var lines=Storage.Split('\n');
 // Safety payload is the first line after the header; old payloads contain no newlines.
 recoveryStorage=lines.Length>1?lines[1]:"";
 if(lines.Length>2)recEnabled=lines[2].TrimEnd('\r')!="OFF";
 int tailStart=Storage.IndexOf('\n',RecHeader.Length);
 if(tailStart>=0)recSavedTail=Storage.Substring(tailStart+1);
 for(int i=3;i<lines.Length;i++){
  if(lines[i].StartsWith("S|"))RecPush(recSamples,lines[i].Substring(2).TrimEnd('\r'),RecCapacity);
  else if(lines[i].StartsWith("E|"))RecPush(recEvents,lines[i].Substring(2).TrimEnd('\r'),RecEventCapacity);
 }
}
void RecPersistSafety(){Storage=RecHeader+recoveryStorage+"\n"+recSavedTail;}
void RecPersist(){
 var b=new StringBuilder().AppendLine(recEnabled?"ON":"OFF");
 foreach(var s in recSamples)b.Append("S|").AppendLine(s);
 foreach(var e in recEvents)b.Append("E|").AppendLine(e);
 recSavedTail=b.ToString();RecPersistSafety();
}
string RecSnapshot(){
 if(rc==null)return "REMOTE MISSING";
 var v=rc.GetShipVelocities();double req=0, act=0, peak=0, gyro=0;int nt=0, ng=0, tw=0, gw=0;
 Vector3D reqVec=Vector3D.Zero, actVec=Vector3D.Zero;
 foreach(var t in thr){if(t.IsWorking)tw++;double o=t.ThrustOverridePercentage;double a=t.CurrentThrust;double r=o*t.MaxEffectiveThrust;if(o>0.0001){nt++;peak=Math.Max(peak,o);}if(t.IsWorking){req+=r;act+=a;reqVec+=t.WorldMatrix.Backward*r;actVec+=t.WorldMatrix.Backward*a;}}
 foreach(var g in gyros){if(g.IsWorking)gw++;if(g.GyroOverride){ng++;gyro=Math.Max(gyro,Math.Sqrt(g.Pitch*g.Pitch+g.Yaw*g.Yaw+g.Roll*g.Roll));}}
 string dds=dockId==0?"none":F(clock-dockSeen)+"s,"+RV(dockPos);
 string dist=dockId==0||dock==null?"NA":F(Vector3D.Distance(dock.GetPosition(),dockPos));
 return "own="+ControlOwner()+"|mode="+mode+"|pam="+RT(recPam)+"|phase="+effectivePhase+"|hand="+handover+"|lock="+locked+"|guard="+RT(guardState)+"|dock="+(dock==null?"missing":dock.Status.ToString())+"|gps="+RV(rc.GetPosition())+"|v="+RV(v.LinearVelocity)+"|speed="+F(v.LinearVelocity.Length())+"|w="+RV(v.AngularVelocity)+"|damp="+rc.DampenersOverride+"|auto="+rc.IsAutoPilotEnabled+"|pilot="+rc.IsUnderControl+"|massLast="+F(massNow)+"|oreLast="+F(oreNow)+"|portDist="+dist+"|dds="+dds+"|port="+dockId+"|th="+nt+"/"+tw+"|peak="+F(peak)+"|reqN="+F(req)+"|actN="+F(act)+"|reqVec="+RV(reqVec)+"|actVec="+RV(actVec)+"|gyro="+ng+"/"+gw+","+F(gyro)+"|stage="+RT(approachStatus)+"|last="+RT(last);
}
void RecTick(){
 if(!recEnabled || Runtime.CurrentInstructionCount>Runtime.MaxInstructionCount*0.65)return;
 // Observe PAM directly rather than relying on phase cache during NSS docking.
 if(clock>=recPamNext){recPam=ReadPamState();recPamNext=clock+0.2;}
 string key=ControlOwner()+"|"+mode+"|"+StableState(recPam)+"|"+effectivePhase+"|"+handover+"|"+locked+"|"+(dock==null?"missing":dock.Status.ToString());
 if(key!=recKey){RecEvent("STATE "+key);recKey=key;}
 if(clock<recNext)return;
 recNext=clock+2;
 // Do not consume the remaining instruction budget of the flight controller.
 if(Runtime.CurrentInstructionCount>Runtime.MaxInstructionCount*0.65)return;
 RecPush(recSamples,RecTime()+" | "+RecSnapshot(),RecCapacity);
}
void RecSafeTick(){try{RecTick();}catch(Exception e){recError=RT(e.Message);recEnabled=false;}}
string RecStatus(){return "FW NSS 2.2.6-alpha1 REC "+(recEnabled?"ON":"OFF")+" | samples "+recSamples.Count+"/"+RecCapacity+" | events "+recEvents.Count+"/"+RecEventCapacity+(recError==""?"":" | error: "+recError);}
void RecExport(string payload){
 string old=Me.CustomData??"";int a=old.IndexOf(RecBegin,StringComparison.Ordinal), z=old.IndexOf(RecEnd,StringComparison.Ordinal);
 if(a>=0 && z>=a)old=old.Remove(a,z+RecEnd.Length-a);
 else if(a>=0 || z>=0){Echo("REC export refused: incomplete existing marker; repair Custom Data first");return;}
 string result=old+(old.Length==0||old.EndsWith("\n")?"":"\n")+RecBegin+"\n"+payload+"\n"+RecEnd;
 if(result.Length>90000){Echo("REC export too large; use EXPORTLOG 1..5 or EVENTS; preserve other Custom Data");return;}
 Me.CustomData=result;RecPersist();Echo("REC exported to Custom Data ("+payload.Length+" chars)");
}
void RecExportPage(int page){
 var b=new StringBuilder(RecStatus()).AppendLine().AppendLine("UTC + session seconds; vectors world XYZ; units m/s, rad/s, N; req=override only; mass/ore cached; owner inferred");
 if(page==0){b.AppendLine("EVENTS");foreach(var e in recEvents)b.AppendLine(e);}
 else {b.AppendLine("SAMPLES page "+page+" (oldest first; 60/page)");int i=0;foreach(var s in recSamples){if(i>=(page-1)*60 && i<page*60)b.AppendLine(s);i++;}}
 RecExport(b.ToString());
}
void RecDebug(){
 recPam=ReadPamState();var b=new StringBuilder(RecStatus()).AppendLine().AppendLine(RecTime()+" | "+RecSnapshot());
 if(pam!=null)b.AppendLine("PAM enabled="+pam.Enabled+" working="+pam.IsWorking).AppendLine(pam.DetailedInfo);
 foreach(var t in thr)b.AppendLine("THR "+RT(t.CustomName)+" enabled="+t.Enabled+" working="+t.IsWorking+" override="+F(t.ThrustOverridePercentage)+" actualN="+F(t.CurrentThrust)+" maxN="+F(t.MaxEffectiveThrust)+" axis="+RV(t.WorldMatrix.Backward));
 foreach(var g in gyros)b.AppendLine("GYRO "+RT(g.CustomName)+" enabled="+g.Enabled+" working="+g.IsWorking+" override="+g.GyroOverride+" pitch/yaw/roll="+F(g.Pitch)+","+F(g.Yaw)+","+F(g.Roll));
 foreach(var d in drills)b.AppendLine("DRILL "+RT(d.CustomName)+" enabled="+d.Enabled+" working="+d.IsWorking);
 b.AppendLine("Sensors: "+(sf==null||sr==null?"missing":EnvelopeReport())).AppendLine("HANDOVER: "+handoverNote).AppendLine(DockReport());
 RecExport(b.ToString());
}
bool RecCommand(string cmd){
 if(cmd=="REC ON"){recEnabled=true;recError="";recNext=-1;recKey="";RecEvent("REC ON");RecPersist();Echo(RecStatus());return true;}
 if(cmd=="REC OFF"){RecEvent("REC OFF");recEnabled=false;RecPersist();Echo(RecStatus());return true;}
 if(cmd=="REC STATUS"){Echo(RecStatus());return true;}
 if(cmd=="LOGCLEAR"){recSamples.Clear();recEvents.Clear();recNoiseAt.Clear();recNoiseCount.Clear();recKey="";recNext=-1;RecPersist();return false;}
 if(cmd=="DEBUG"){RecDebug();return true;}
 if(cmd=="EXPORTLOG EVENTS"){RecExportPage(0);return true;}
 if(cmd.StartsWith("EXPORTLOG ")){int p;if(int.TryParse(cmd.Substring(10),out p)&&p>=1&&p<=5)RecExportPage(p);else Echo("Use EXPORTLOG 1..5 or EXPORTLOG EVENTS");return true;}
 if(cmd=="EXPORTLOG"){
  var b=new StringBuilder(RecStatus()).AppendLine().AppendLine("EVENTS");foreach(var e in recEvents)b.AppendLine(e);b.AppendLine("SAMPLES | UTC + session seconds | world XYZ | req=override only; owner inferred");foreach(var s in recSamples)b.AppendLine(s);RecExport(b.ToString());return true;
 }
 return false;
}
