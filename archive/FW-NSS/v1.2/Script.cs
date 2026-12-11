// FW NSS 1.2 - Space Engineers vanilla. Starts in monitor mode.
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
double elapsed, prevSpeed=-1, prevMass, measured, learned=1, nominal, massNow, forceNow, safeSpeed, scanRange, scanAge=999, clearRemaining, lastStop;
int interventions, samples;
bool haveClear, calibration;
Vector3D clearDir, brakeDir;
string phase="CRUISE";
const double Reaction=2, Margin=10, Derate=0.65;
public Program(){ Init(); Runtime.UpdateFrequency=UpdateFrequency.Update10; }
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
 elapsed+=dt; scanAge+=dt;
 if(cmd=="CRUISE" || cmd=="APPROACH" || cmd=="DOCKING") {phase=cmd;haveClear=false;}
 if(cmd=="CALRESET" && mode!="HOLD"){learned=1;samples=0;measured=0;}

 if(cmd=="REFRESH"){Init(); if(mode!="HOLD")mode="MONITOR";}
 if(cmd=="MONITOR" && mode!="HOLD")mode="MONITOR";
 if(cmd=="ARM" && mode!="HOLD")mode="ARMED";
 if(cmd=="RESET" && mode=="HOLD" && rc!=null && rc.GetShipSpeed()<0.2){mode="MONITOR";last="Hold released; enable PAM manually";haveClear=false;calibration=false;}
 if(rc==null || pam==null || dock==null || front==null || rear==null || sf==null || sr==null){mode="MONITOR"; Echo("FW NSS 1.2 - BLOCK CHECK");
 Diagnose("Remote",rc); Diagnose("PAM",pam); Diagnose("Dock",dock);
 Diagnose("Front camera",front); Diagnose("Rear camera",rear);
 Diagnose("Front sensor",sf); Diagnose("Rear sensor",sr); return;}
 if(cmd=="BRAKE") Brake("Manual brake");
 if(mode=="HOLD"){
 Hold(); double hs=rc.GetShipSpeed();
 if(calibration && dt>=0.05 && dt<=0.5 && prevSpeed>2 && hs>0.5 && nominal>0.01){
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
 if(dock.Status==MyShipConnectorStatus.Connected){haveClear=false;Report(speed,0,"DOCKED");return;}
 bool mining=false; foreach(var d in drills) if(d.Enabled && d.IsWorking) mining=true;
 if(speed<0.5 || mining){haveClear=false;Report(speed,0,mining?"DRILLS ON - bypass":"Stationary");return;}
 Vector3D dir=v/speed;
 double force=0; foreach(var t in thr) if(t.IsWorking) force+=Math.Max(0,Vector3D.Dot(t.WorldMatrix.Backward,-dir))*t.MaxEffectiveThrust;
 double mass=rc.CalculateShipMass().PhysicalMass;
 massNow=mass;forceNow=force;
 nominal=mass>0?force/mass:0;
 double accel=Math.Max(0,nominal*Derate*learned-Vector3D.Dot(rc.GetNaturalGravity(),dir));
 double stop=accel>0.01?speed*speed/(2*accel):10000;
 lastStop=stop;
 double range=Math.Max(15,stop+speed*Reaction+Margin);
 IMyCameraBlock cam=Vector3D.Dot(front.WorldMatrix.Forward,dir)>Vector3D.Dot(rear.WorldMatrix.Forward,dir)?front:rear;
 IMySensorBlock sensor=cam==front?sf:sr;
 bool aligned=Vector3D.Dot(cam.WorldMatrix.Forward,dir)>0.97;
 if(haveClear){clearRemaining=Math.Max(0,clearRemaining-speed*dt);if(Vector3D.Dot(clearDir,dir)<0.995 || scanAge>1)haveClear=false;}
 bool danger=false; string why="";
 scanRange=cam.AvailableScanRange;
 if(aligned && cam.IsWorking && cam.CanScan(range+speed)){
  var hit=cam.Raycast(range+speed); scanAge=0;scan="Clear ray";haveClear=false;
  if(!hit.IsEmpty() && hit.EntityId!=Me.CubeGrid.EntityId){scan=hit.Name;danger=true;why="Ray: "+hit.Name;}
  else if(hit.IsEmpty()){haveClear=true;clearRemaining=range+speed;clearDir=dir;}
 } else scan=aligned?"Ray charging/unavailable":"Lateral motion - blind";
 if(aligned && sensor.IsWorking){hits.Clear();sensor.DetectedEntities(hits);foreach(var h in hits){if(h.EntityId!=Me.CubeGrid.EntityId && !h.IsEmpty()){danger=true;why="Sensor: "+h.Name;break;}}}
 double usable=haveClear?Math.Max(0,clearRemaining-Margin):0;
 safeSpeed=accel>0.01?Math.Max(0,Math.Sqrt(accel*accel*Reaction*Reaction+2*accel*usable)-accel*Reaction):0;
 double cap=phase=="DOCKING"?0.5:phase=="APPROACH"?10:50;
 safeSpeed=Math.Min(cap,safeSpeed);
 // Docking remains supervised: no automatic alignment or target exceptions.
 if(danger)last=why;
 if(mode=="ARMED" && phase!="DOCKING" && dock.Status!=MyShipConnectorStatus.Connectable){
  if(danger && speed>=3)Brake(why);
  else if(speed>cap)Brake("Phase speed exceeded");
  else if(speed>=3 && (!haveClear || range>clearRemaining+1))Brake("Insufficient verified scan");
 }
 Report(speed,stop,mode=="HOLD"?"HOLD":danger?"OBSTACLE":scan);
}

void Brake(string why){
 if(pam!=null){pam.TryRun("STOP");pam.Enabled=false;}
 if(mode!="HOLD"){
 interventions++; prevSpeed=rc.GetShipSpeed();
 Vector3D bv=rc.GetShipVelocities().LinearVelocity;
 calibration=why!="Manual brake" && prevSpeed>2 && nominal>0.01 && rc.GetNaturalGravity().Length()<0.1;
 if(calibration)brakeDir=Vector3D.Normalize(bv);
}
 mode="HOLD";last=why;haveClear=false;Hold();
}
void Hold(){
 if(pam!=null)pam.Enabled=false;
 foreach(var t in thr)t.ThrustOverridePercentage=0;
 foreach(var g in gyros)g.GyroOverride=false;
 foreach(var d in drills)d.Enabled=false;
 if(rc!=null){rc.SetAutoPilotEnabled(false);rc.DampenersOverride=true;}
}
void Report(double speed,double stop,string state){
 string s="FW // NSS v1.2\nMODE: "+mode+"\nSTATE: "+state+"\nSPEED: "+speed.ToString("0.0")+" m/s\nEST STOP: "+stop.ToString("0.0")+" m\nLAST: "+last;
 Echo(s); var lcd=Me.GetSurface(0);lcd.ContentType=ContentType.TEXT_AND_IMAGE;lcd.FontSize=0.7f;lcd.WriteText(s); if(panel!=null){panel.ContentType=ContentType.TEXT_AND_IMAGE;panel.FontSize=0.65f;panel.WriteText(s);}
}
