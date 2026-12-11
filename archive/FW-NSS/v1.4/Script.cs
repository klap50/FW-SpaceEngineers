// FW NSS 1.4 - Space Engineers vanilla. Starts in monitor mode.
IMyRemoteControl rc;
IMyProgrammableBlock pam;
IMyCameraBlock front, rear;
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
public void Save(){ Persist(); }
void Persist(){
 if(!locked){Storage="";return;}
 var b=new StringBuilder(savedDamp?"1":"0");
 foreach(var p in saved)b.Append(";").Append(p.Key).Append(":").Append(p.Value?1:0);
 Storage=b.ToString();
}
void Recover(){
 if(string.IsNullOrEmpty(Storage))return;
 var parts=Storage.Split(';');savedDamp=parts[0]=="1";
 for(int i=1;i<parts.Length;i++){var p=parts[i].Split(':');long id;if(p.Length==2 && long.TryParse(p[0],out id))saved[id]=p[1]=="1";}
 locked=true;mode="HOLD";Runtime.UpdateFrequency=UpdateFrequency.Update1;last="Recovered emergency lock";
}
void Release(){
 foreach(var t in thr){bool was;if(saved.TryGetValue(t.EntityId,out was)){t.ThrustOverridePercentage=0;t.Enabled=was;}}
 rc.DampenersOverride=savedDamp;locked=false;saved.Clear();Persist();Runtime.UpdateFrequency=UpdateFrequency.Update10;
}

bool haveClear, calibration;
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
 if(!pamAware || rc.IsUnderControl || phase=="DOCKING")return;
 if(st=="MINING" && mining){effectivePhase="MINING";tunnel=true;}
 else if(st=="FLYING TO XY POSITION" || st=="RETURNING" || st=="FLYING TO DROP POS"){
  effectivePhase="TRANSIT";
 }
 // Explicit extraction labels only; generic Returning is NOT sufficient.
 else if(st=="EXTRACTING" || st=="LEAVING TUNNEL" || st=="RETRACTING" || st=="FLYING BACKWARD"){
  effectivePhase="EXTRACTING";tunnel=true;
 }
 else if(st=="DOCKING" || st=="APPROACHING DOCK" || st=="ALIGNING" || st=="RETRY DOCKING") effectivePhase="DOCK APPROACH";
 else if(st=="UNDOCKING")effectivePhase="DEPARTURE";
}
bool IgnoreHit(MyDetectedEntityInfo h,double speed){
 return tunnel && speed<=TunnelSpeed && h.Type==MyDetectedEntityType.Asteroid;
}
const double Reaction=2, Margin=10, Derate=0.65;
public Program(){ Init(); Runtime.UpdateFrequency=UpdateFrequency.Update10; Recover(); }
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
 thr.Clear(); gyros.Clear(); drills.Clear();
 GridTerminalSystem.GetBlocksOfType(thr,b=>b.CubeGrid==Me.CubeGrid);
 GridTerminalSystem.GetBlocksOfType(gyros,b=>b.CubeGrid==Me.CubeGrid);
 GridTerminalSystem.GetBlocksOfType(drills,b=>b.CubeGrid==Me.CubeGrid);
}
public void Main(string argument,UpdateType source){
 string cmd=argument.Trim().ToUpperInvariant();
 double dt=Runtime.TimeSinceLastRun.TotalSeconds;
 if(dt<0)dt=0;
 scanAge+=dt;
 if(cmd=="CRUISE" || cmd=="APPROACH" || cmd=="DOCKING") {phase=cmd;haveClear=false;}
 if(cmd=="PAMAUTO")pamAware=true;
 if(cmd=="PAMOFF")pamAware=false;
 if(cmd=="CALRESET" && mode!="HOLD"){learned=1;samples=0;measured=0;}

 if(cmd=="REFRESH" && mode!="HOLD"){Init();mode="MONITOR";haveClear=false;}
 if(cmd=="MONITOR" && mode!="HOLD")mode="MONITOR";
 if(cmd=="ARM" && mode!="HOLD"){mode="ARMED";haveClear=false;}
 if(cmd=="RESET" && mode=="HOLD" && rc!=null && rc.GetShipSpeed()<0.2){Release();mode="MONITOR";last="Hold released; enable PAM manually";haveClear=false;calibration=false;}
 if(rc==null || pam==null || dock==null || front==null || rear==null || sf==null || sr==null){if(!locked)mode="MONITOR"; Echo("FW NSS 1.4 - BLOCK CHECK");
 Diagnose("Remote",rc); Diagnose("PAM",pam); Diagnose("Dock",dock);
 Diagnose("Front camera",front); Diagnose("Rear camera",rear);
 Diagnose("Front sensor",sf); Diagnose("Rear sensor",sr); return;}
 if(cmd=="BRAKE" && dock.Status!=MyShipConnectorStatus.Connected) Brake("Manual brake");
 if(mode=="HOLD"){
 Hold(); double hs=rc.GetShipSpeed();
 if(calibration && dt>=0.01 && dt<=0.5 && prevSpeed>2 && hs>0.5 && nominal>0.01){
  Vector3D hv=rc.GetShipVelocities().LinearVelocity;
  if(Vector3D.Dot(Vector3D.Normalize(hv),brakeDir)>0.97){
   measured=Math.Max(0,(prevSpeed-hs)/dt);
   double ratio=Math.Max(0.05,Math.Min(1,measured/nominal));
   learned=Math.Min(learned,ratio); samples++;
  }
 }
 prevSpeed=hs; Report(hs,lastStop,"HOLD");return;
}
 Vector3D v=rc.GetShipVelocities().LinearVelocity; double speed=v.Length();
 if(dock.Status==MyShipConnectorStatus.Connected){haveClear=false;pamState=ReadPamState();effectivePhase="DOCKED";tunnel=false;Report(speed,0,"DOCKED");return;}
 bool mining=false; foreach(var d in drills) if(d.Enabled && d.IsWorking) mining=true;
 string oldPhase=effectivePhase; UpdatePhase(mining,speed); if(oldPhase!=effectivePhase)haveClear=false;
 if(speed<0.5){haveClear=false;Report(speed,0,"Stationary");return;}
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
 if(aligned && sensor.IsWorking){hits.Clear();sensor.DetectedEntities(hits);foreach(var h in hits){if(h.EntityId!=Me.CubeGrid.EntityId && !h.IsEmpty() && !IgnoreHit(h,speed)){danger=true;why="Sensor: "+h.Name;break;}}}
 if(tunnel){IMySensorBlock other=sensor==sf?sr:sf; if(other.IsWorking){hits.Clear();other.DetectedEntities(hits);foreach(var h in hits){if(h.EntityId!=Me.CubeGrid.EntityId && !h.IsEmpty() && !IgnoreHit(h,speed)){danger=true;why="Sensor: "+h.Name;break;}}}}
 double usable=haveClear?Math.Max(0,clearRemaining-Margin):0;
 safeSpeed=accel>0.01?Math.Max(0,Math.Sqrt(accel*accel*Reaction*Reaction+2*accel*usable)-accel*Reaction):0;
 double cap=tunnel?TunnelSpeed:phase=="DOCKING"?0.5:phase=="APPROACH"?10:50;
 safeSpeed=Math.Min(cap,safeSpeed);
 // Docking remains supervised: no automatic alignment or target exceptions.
 if(danger)last=why;
 if(mode=="ARMED" && phase!="DOCKING"){
  if(danger && speed>=0.5)Brake(why);
  else if(speed>cap)Brake("Phase speed exceeded");
  else if(!tunnel && speed>=0.5 && (!haveClear || range>clearRemaining+1))Brake("Insufficient verified scan");
 }
 Report(speed,stop,mode=="HOLD"?"HOLD":danger?"OBSTACLE":scan);
}

void Brake(string why){
 if(pam!=null){pam.TryRun("STOP");pam.Enabled=false;}
 if(mode!="HOLD"){
 saved.Clear();foreach(var t in thr)saved[t.EntityId]=t.Enabled; savedDamp=rc.DampenersOverride;locked=true;Persist();
 interventions++; prevSpeed=rc.GetShipSpeed();
 Vector3D bv=rc.GetShipVelocities().LinearVelocity;
 calibration=why!="Manual brake" && prevSpeed>2 && nominal>0.01 && rc.GetNaturalGravity().Length()<0.1;
 if(calibration)brakeDir=Vector3D.Normalize(bv);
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
  if(gravity){t.ThrustOverridePercentage=0;t.Enabled=was;continue;}
  bool braking=was && speed>0.2 && Vector3D.Dot(t.WorldMatrix.Backward,-v/speed)>0.10;
  if(braking){t.Enabled=true;t.ThrustOverridePercentage=1f;}
  else {t.ThrustOverridePercentage=0;t.Enabled=false;}
 }
 foreach(var g in gyros)g.GyroOverride=false;
 foreach(var d in drills)d.Enabled=false;
 rc.DampenersOverride=gravity;
}
void Report(double speed,double stop,string state){
 if(mode=="HOLD" && (++reportTick%6)!=0)return;
 string s="FW // NSS v1.4\nMODE: "+mode+"\nSTATE: "+state+"\nPAM: "+pamState+"\nPHASE: "+effectivePhase+"\nTUNNEL: "+(tunnel?"YES":"NO")+"\nSPEED: "+speed.ToString("0.0")+" m/s\nEST STOP: "+stop.ToString("0.0")+" m\nMASS: "+massNow.ToString("0")+" kg\nBRAKE FORCE: "+(forceNow/1000).ToString("0.0")+" kN\nREAL DECEL: "+measured.ToString("0.00")+" m/s2\nFACTOR: "+learned.ToString("0.00")+" / "+samples+"\nSAFE SPEED EST: "+safeSpeed.ToString("0.0")+" m/s\nCAM RANGE: "+scanRange.ToString("0")+" m\nHIT RANGE: "+(obstacle<0?"N/A":obstacle.ToString("0.0")+" m")+"\nDAMPENERS: "+(rc.DampenersOverride?"ON":"OFF")+"\nLOCK: "+(locked?"ON":"OFF")+"\nSTOPS: "+interventions+"\nLAST: "+last;
 Echo(s); var lcd=Me.GetSurface(0);lcd.ContentType=ContentType.TEXT_AND_IMAGE;lcd.FontSize=0.7f;lcd.WriteText(s); if(panel!=null){panel.ContentType=ContentType.TEXT_AND_IMAGE;panel.FontSize=0.65f;panel.WriteText(s);}
}
