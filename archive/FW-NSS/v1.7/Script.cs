// FW NSS 1.7 - Space Engineers vanilla. Starts in monitor mode.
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
 if(approachActive){Storage="DOCK20_ACTIVE";return;}
 if(!locked){Storage="";return;}
 var b=new StringBuilder(savedDamp?"1":"0");
 foreach(var p in saved)b.Append(";").Append(p.Key).Append(":").Append(p.Value?1:0);
 Storage=b.ToString();
}
void Recover(){
 if(string.IsNullOrEmpty(Storage))return;
 if(Storage=="DOCK20_ACTIVE"){foreach(var t in thr)t.ThrustOverridePercentage=0;foreach(var g in gyros)g.GyroOverride=false;if(rc!=null)rc.DampenersOverride=true;Storage="";last="Interrupted DOCK20 released";return;}
 var parts=Storage.Split(';');savedDamp=parts[0]=="1";
 for(int i=1;i<parts.Length;i++){var p=parts[i].Split(':');long id;if(p.Length==2 && long.TryParse(p[0],out id))saved[id]=p[1]=="1";}
 locked=true;mode="HOLD";Runtime.UpdateFrequency=UpdateFrequency.Update1;last="Recovered emergency lock";
}
void Release(){
 foreach(var t in thr){bool was;if(saved.TryGetValue(t.EntityId,out was)){t.ThrustOverridePercentage=0;t.Enabled=was;}}
 rc.DampenersOverride=savedDamp;locked=false;saved.Clear();Persist();Runtime.UpdateFrequency=UpdateFrequency.Update10;
}

bool haveClear, calibration;
double calTime, calStart, calNominal, clock, logUntil;
string lastLogged="";
Queue<string> events=new Queue<string>();
Vector3D miningPos, miningDir;
bool miningHistory;
double miningTime;
void Log(string message){
 if(events.Count>=50)events.Dequeue();
 events.Enqueue(clock.ToString("0.0")+"s "+message);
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
 if(!pamAware || phase=="DOCKING") {miningHistory=false;return;}
 if(st=="OFFLINE" || st=="UNKNOWN"){effectivePhase=st;miningHistory=false;return;}
 Vector3D pos=rc.GetPosition();
 Vector3D vel=rc.GetShipVelocities().LinearVelocity;
 if(Prefix(st,"MINING")){
  effectivePhase="MINING";tunnel=mining && !rc.IsUnderControl;
  if(!miningHistory){miningDir=Vector3D.Zero;}
  miningHistory=true;miningTime=clock;miningPos=pos;
  if(speed>0.2)miningDir=vel/speed;
 } else if(Prefix(st,"EXTRACTING") || Prefix(st,"LEAVING TUNNEL") || Prefix(st,"RETRACTING") || Prefix(st,"FLYING BACKWARD") || Prefix(st,"RETURNING TO DOCK") || Prefix(st,"RETURNING")){
  effectivePhase="RETURNING";
  bool recent=miningHistory && clock-miningTime<120 && Vector3D.Distance(pos,miningPos)<60;
  bool reverse=speed>0.2 && miningDir.Length()>0.9 && Vector3D.Dot(vel/speed,miningDir)<-0.8;
  if(recent && reverse && speed<=TunnelSpeed && !rc.IsUnderControl){effectivePhase="EXTRACTING";tunnel=true;}
  if(!recent || speed>TunnelSpeed)miningHistory=false;
 } else {
  miningHistory=false;
  if(Prefix(st,"FLYING TO JOB POSITION") || Prefix(st,"FLYING TO JOB AREA"))effectivePhase="APPROACH";
  else if(Prefix(st,"FLYING TO XY POSITION") || Prefix(st,"FLYING TO DROP POS") || Prefix(st,"FLYING TO PATH"))effectivePhase="TRANSIT";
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
public Program(){ listener=IGC.RegisterBroadcastListener("FW.DDS.1"); Init(); Runtime.UpdateFrequency=UpdateFrequency.Update10; Recover(); }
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
 scanAge+=dt;clock+=dt; ReceiveDock();
 if(cmd=="LOG")logUntil=clock+30;
 if(cmd=="LIVE")logUntil=0;
 if(cmd=="LOGCLEAR"){events.Clear();lastLogged="";logUntil=0;}
 if(cmd=="CRUISE" || cmd=="APPROACH" || cmd=="DOCKING") {phase=cmd;haveClear=false;}
 if(cmd=="PAMAUTO")pamAware=true;
 if(cmd=="PAMOFF")pamAware=false;
 if(cmd=="CALRESET" && mode!="HOLD"){learned=1;samples=0;measured=0;}

 if(cmd=="REFRESH" && mode!="HOLD" && !approachActive){Init();mode="MONITOR";haveClear=false;}
 if(cmd=="MONITOR" && mode!="HOLD" && !approachActive)mode="MONITOR";
 if(cmd=="ARM" && mode!="HOLD" && !approachActive){mode="ARMED";haveClear=false;}
 if(cmd=="RESET" && mode=="HOLD" && rc!=null && rc.GetShipSpeed()<0.2){Release();mode="MONITOR";last="Hold released; enable PAM manually";haveClear=false;calibration=false;miningHistory=false;Log("RESET");}
 if(rc==null || pam==null || dock==null || front==null || rear==null || sf==null || sr==null){if(!locked)mode="MONITOR"; Echo("FW NSS 1.7 - BLOCK CHECK");
 Diagnose("Remote",rc); Diagnose("PAM",pam); Diagnose("Dock",dock);
 Diagnose("Front camera",front); Diagnose("Rear camera",rear);
 Diagnose("Front sensor",sf); Diagnose("Rear sensor",sr); return;}
 if(cmd=="DOCK20" && !approachActive && !locked) StartApproach();
 if(approachActive){
  if(cmd=="ABORT" || cmd=="STOP" || cmd=="MONITOR" || cmd=="BRAKE" || cmd=="RESET" || cmd=="REFRESH"){EndApproach("Operator abort",false);return;}
  ApproachTick(dt);return;
 }
 if(cmd=="BRAKE" && dock.Status!=MyShipConnectorStatus.Connected) Brake("Manual brake");
 if(mode=="HOLD"){
 Hold(); double hs=rc.GetShipSpeed();
 if(calibration){
  Vector3D hv=rc.GetShipVelocities().LinearVelocity;
  if(dt>0.5 || hs<=0.5 || Vector3D.Dot(hv/Math.Max(hs,0.001),brakeDir)<0.97){calibration=false;}
  else if(dt>0){
   calTime+=dt;
   if(calTime>=0.5){
    measured=Math.Max(0,(calStart-hs)/calTime);
    double ratio=Math.Max(0.05,Math.Min(1,measured/calNominal));
    // Downward adaptation is faster; upward recovery requires repeated valid windows.
    learned=learned+(ratio-learned)*(ratio<learned?0.5:0.1);samples++;
    calStart=hs;calTime=0;
   }
  }
 }
 prevSpeed=hs; Report(hs,lastStop,"HOLD");return;
}
 Vector3D v=rc.GetShipVelocities().LinearVelocity; double speed=v.Length();
 if(dock.Status==MyShipConnectorStatus.Connected){haveClear=false;pamState=ReadPamState();effectivePhase="DOCKED";tunnel=false;Report(speed,0,"DOCKED");return;}
 bool mining=false; foreach(var d in drills) if(d.Enabled && d.IsWorking) mining=true;
 string oldPhase=effectivePhase; UpdatePhase(mining,speed); if(oldPhase!=effectivePhase)haveClear=false;
 if(speed<0.5){haveClear=false;safeSpeed=0;massNow=rc.CalculateShipMass().PhysicalMass;forceNow=0;Report(speed,0,"Stationary");return;}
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
 double cap=tunnel?TunnelSpeed:phase=="DOCKING"?0.5:effectivePhase=="APPROACH"?10:50;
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
 Log("BRAKE: "+why);interventions++; prevSpeed=rc.GetShipSpeed();
 Vector3D bv=rc.GetShipVelocities().LinearVelocity;
 calibration=why!="Manual brake" && prevSpeed>2 && nominal>0.01 && rc.GetNaturalGravity().Length()<0.1;
 if(calibration){brakeDir=Vector3D.Normalize(bv);calStart=prevSpeed;calTime=0;calNominal=nominal;}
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
 string key=effectivePhase+" / "+StableState(pamState);
 if(key!=lastLogged){Log(key);lastLogged=key;}

 if(mode=="HOLD" && (++reportTick%6)!=0)return;
 string s="FW // NSS v1.7\nMODE: "+mode+"\nSTATE: "+state+"\nPAM: "+pamState+"\nPHASE: "+effectivePhase+"\nTUNNEL: "+(tunnel?"YES":"NO")+"\nSPEED: "+speed.ToString("0.0")+" m/s\nEST STOP: "+stop.ToString("0.0")+" m\nMASS: "+massNow.ToString("0")+" kg\nBRAKE FORCE: "+(forceNow/1000).ToString("0.0")+" kN\nREAL DECEL: "+measured.ToString("0.00")+" m/s2\nFACTOR: "+learned.ToString("0.00")+" / "+samples+"\nSAFE SPEED EST: "+safeSpeed.ToString("0.0")+" m/s\nCAM RANGE: "+scanRange.ToString("0")+" m\nHIT RANGE: "+(obstacle<0?"N/A":obstacle.ToString("0.0")+" m")+"\nDAMPENERS: "+(rc.DampenersOverride?"ON":"OFF")+"\nLOCK: "+(locked?"ON":"OFF")+"\nSTOPS: "+interventions+"\nLAST: "+last;
 s+=DockReport();
 if(clock<logUntil){var logText=new StringBuilder("FW NSS 1.7 - LOG (LIVE to exit)\n");foreach(var e in events)logText.AppendLine(e);Echo(logText.ToString());}else Echo(s); var lcd=Me.GetSurface(0);lcd.ContentType=ContentType.TEXT_AND_IMAGE;lcd.FontSize=0.7f;lcd.WriteText(s); if(panel!=null){panel.ContentType=ContentType.TEXT_AND_IMAGE;panel.FontSize=0.65f;panel.WriteText(s);}
}

string StableState(string raw){
 string t=raw.Trim(); int i=t.LastIndexOf(' ');
 if(i>=0 && t.EndsWith("m",StringComparison.OrdinalIgnoreCase)){
  double d; if(double.TryParse(t.Substring(i+1,t.Length-i-2),out d))return t.Substring(0,i);
 }
 return t;
}
IMyBroadcastListener listener;
long dockSource, dockId, dockSeq;
Vector3D dockPos,dockForward,dockUp;
double dockSeen=-999;
string dockName="FW-Dock-01";
void ReceiveDock(){
 int budget=30;
 while(listener.HasPendingMessage && budget-->0){
  var msg=listener.AcceptMessage();
  if(!(msg.Data is MyTuple<string,long,long,Vector3D,Vector3D,Vector3D>))continue;
  var p=(MyTuple<string,long,long,Vector3D,Vector3D,Vector3D>)msg.Data;
  if(!string.Equals(p.Item1.Trim(),dockName,StringComparison.OrdinalIgnoreCase))continue;
  if(clock-dockSeen<3 && (msg.Source!=dockSource || p.Item2!=dockId))continue;
  dockSource=msg.Source;dockId=p.Item2;dockSeq=p.Item3;dockPos=p.Item4;dockForward=p.Item5;dockUp=p.Item6;dockSeen=clock;
 }
}
string DockReport(){
 if(clock-dockSeen>3)return "\nDDS: OFFLINE / STALE";
 Vector3D origin=dock!=null?dock.GetPosition():Me.GetPosition();
 return "\nDDS: LIVE "+dockName+"\nDDS DIST: "+Vector3D.Distance(origin,dockPos).ToString("0.0")+" m\nDDS AGE: "+(clock-dockSeen).ToString("0.0")+" s\nDDS TX: "+dockSeq+"\nDDS XYZ: "+dockPos.ToString()+"\nDDS FORWARD: "+dockForward.ToString()+"\nDDS UP: "+dockUp.ToString();
}

// Experimental static-mothership approach. Never calls Connect().
bool approachActive;
Vector3D approachPort, approachForward, approachUp;
long approachSource, approachId;
double approachStart, alignedSince=-1;
string approachStatus="IDLE";
const double HoldDistance=20;
void StartApproach(){
 if(clock-dockSeen>0.75 || dock.Status!=MyShipConnectorStatus.Unconnected || rc.GetShipSpeed()>0.3 || rc.GetNaturalGravity().Length()>0.05 || rc.IsUnderControl || !rc.IsWorking || gyros.Count==0){last="DOCK20 rejected: link, dock, speed, gravity or pilot";return;}
 if(pam.Enabled){last="DOCK20 rejected: turn PAM OFF first";return;}
 foreach(var t in thr)if(t.ThrustOverridePercentage>0.001f){last="DOCK20 rejected: existing thrust override";return;}
 foreach(var g in gyros)if(g.GyroOverride){last="DOCK20 rejected: existing gyro override";return;}
 Vector3D offset=dock.GetPosition()-dockPos;
 double axial=Vector3D.Dot(offset,dockForward);
 double lateral=(offset-dockForward*axial).Length();
 if(axial<22 || axial>100 || lateral>5 || Vector3D.Dot(dock.WorldMatrix.Forward,-dockForward)<0.85){last="DOCK20 rejected: start 22-100m in front, within 5m of axis, rear facing dock";return;}
 if(Math.Abs(dockForward.Length()-1)>0.01 || Math.Abs(dockUp.Length()-1)>0.01 || Math.Abs(Vector3D.Dot(dockForward,dockUp))>0.01){last="Invalid dock axes";return;}
 approachPort=dockPos;approachForward=dockForward;approachUp=dockUp;approachSource=dockSource;approachId=dockId;
 approachStart=clock;approachClear=-999;alignedSince=-1;approachActive=true;mode="DOCK20";approachStatus="ALIGN";rc.SetAutoPilotEnabled(false);rc.DampenersOverride=true;Runtime.UpdateFrequency=UpdateFrequency.Update1;Log("DOCK20 start");Persist();
}
void EndApproach(string reason,bool success){
 foreach(var t in thr)t.ThrustOverridePercentage=0;
 foreach(var g in gyros){g.Pitch=0;g.Yaw=0;g.Roll=0;g.GyroOverride=false;}
 rc.DampenersOverride=true;approachActive=false;Persist();mode="MONITOR";Runtime.UpdateFrequency=UpdateFrequency.Update10;haveClear=false;
 approachStatus=success?"READY MANUAL":"ABORTED";last=reason;Log("DOCK20 "+reason);Report(rc.GetShipSpeed(),0,approachStatus);
}
Vector3D LimitVector(Vector3D v,double max){double l=v.Length();return l>max?v*(max/l):v;}
void ApproachTick(double dt){
 Vector3D vel=rc.GetShipVelocities().LinearVelocity;
 if(clock-dockSeen>0.75 || dockSource!=approachSource || dockId!=approachId || Vector3D.Distance(dockPos,approachPort)>0.3 || Vector3D.Dot(dockForward,approachForward)<0.9999 || Vector3D.Dot(dockUp,approachUp)<0.9999 || rc.IsUnderControl || pam.Enabled || dock.Status!=MyShipConnectorStatus.Unconnected || clock-approachStart>180 || dt>0.5){EndApproach("Link/mothership/control changed or timeout",false);return;}
 Vector3D f=dock.WorldMatrix.Forward,u=dock.WorldMatrix.Up,r=dock.WorldMatrix.Right;
 Vector3D df=-dockForward,du=dockUp,dr=Vector3D.Cross(df,du);
 double fDot=Vector3D.Dot(f,df),uDot=Vector3D.Dot(u,du);
 Vector3D omega=LimitVector((Vector3D.Cross(f,df)+Vector3D.Cross(u,du)+Vector3D.Cross(r,dr))*0.8,0.25);
 // Reject near 180-degree roll (cross-product singularity).
 if(uDot< -0.9){EndApproach("Roll too far from target; align manually",false);return;}
 foreach(var g in gyros)if(g.IsWorking){var local=Vector3D.TransformNormal(omega,MatrixD.Transpose(g.WorldMatrix));g.Pitch=(float)local.X;g.Yaw=(float)local.Y;g.Roll=(float)local.Z;g.GyroOverride=true;}
 Vector3D target=dockPos+dockForward*HoldDistance;
 Vector3D error=target-dock.GetPosition();double dist=error.Length();
 double axial=Vector3D.Dot(dock.GetPosition()-dockPos,dockForward);
 double lateral=(dock.GetPosition()-dockPos-dockForward*axial).Length();
 if(axial<19 || lateral>6 || vel.Length()>3){EndApproach("Outside approach envelope",false);return;}
 bool aligned=fDot>0.9994 && uDot>0.9994;
 Vector3D desired=Vector3D.Zero;
 if(aligned && dist>0.25){
  // Only fly if the rear camera can verify the intended travel segment.
  Vector3D dir=error/dist;
  if(Vector3D.Dot(rear.WorldMatrix.Forward,dir)<0.97){if(dist>0.6){EndApproach("Travel outside rear camera cone; reposition manually",false);return;}}
  else {
   double scanDistance=Math.Min(dist+3,Math.Max(5,axial-12));
   Vector3D scanTarget=rear.GetPosition()+dir*scanDistance;
   if(rear.IsWorking && rear.CanScan(scanTarget)){
    var hit=rear.Raycast(scanTarget);
    if(!hit.IsEmpty() && hit.EntityId!=Me.CubeGrid.EntityId){EndApproach("Obstacle on approach: "+hit.Name,false);return;}
    approachClear=clock;approachClearDir=dir;
   }
   if(clock-approachClear<0.5 && Vector3D.Dot(dir,approachClearDir)>0.995)desired=dir*Math.Min(1.5,dist*0.35);
  }
 }
 if(!aligned){approachClear=-999;}
 // All non-mothership sensor contacts are treated as hazards. The existing
 // packet does not carry grid identity, so no sensor contact is exempted by name.
 foreach(var sensor in new[]{sf,sr})if(sensor.IsWorking){hits.Clear();sensor.DetectedEntities(hits);foreach(var h in hits){if(!h.IsEmpty() && h.EntityId!=Me.CubeGrid.EntityId){EndApproach("Sensor contact: "+h.Name,false);return;}}}
 // Keep native dampeners for zero-velocity hold; command only directional thrust.
 double mass=rc.CalculateShipMass().PhysicalMass;
 Vector3D accel=LimitVector((desired-vel)*1.5,0.6);
 Vector3D force=accel*mass;
 foreach(var t in thr){
  if(!t.IsWorking)continue;
  Vector3D axis=t.WorldMatrix.Backward;
  double demand=Math.Max(0,Vector3D.Dot(force,axis)),available=0;
  foreach(var other in thr)if(other.IsWorking && Vector3D.Dot(other.WorldMatrix.Backward,axis)>0.999)available+=other.MaxEffectiveThrust;
  t.ThrustOverridePercentage=(float)(available>0?Math.Min(0.8,demand/available):0);
 }
 if(aligned && dist<0.6 && vel.Length()<0.12 && rc.GetShipVelocities().AngularVelocity.Length()<0.03){if(alignedSince<0)alignedSince=clock;if(clock-alignedSince>1){EndApproach("20m aligned; reverse manually",true);return;}}else alignedSince=-1;
 approachStatus=aligned?"APPROACH":"ALIGN";
 if((++approachReport%10)==0){Echo("FW NSS 1.7 / DOCK20\n"+approachStatus+"\nPORT DIST: "+Vector3D.Distance(dock.GetPosition(),dockPos).ToString("0.00")+" m\nTARGET ERROR: "+dist.ToString("0.00")+" m\nAXIAL: "+axial.ToString("0.00")+" m\nLATERAL: "+lateral.ToString("0.00")+" m\nFORWARD DOT: "+fDot.ToString("0.000")+"\nUP DOT: "+uDot.ToString("0.000")+"\nSPEED: "+vel.Length().ToString("0.00")+" m/s\nABORT to release");}
}
double approachClear=-999;
Vector3D approachClearDir;
int approachReport;
