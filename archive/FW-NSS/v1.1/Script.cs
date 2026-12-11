// FW NSS 1.1 - Space Engineers vanilla. Starts in monitor mode.
IMyRemoteControl rc;
IMyProgrammableBlock pam;
IMyCameraBlock front, rear;
IMySensorBlock sf, sr;
IMyShipConnector dock;
List<IMyThrust> thr = new List<IMyThrust>();
List<IMyGyro> gyros = new List<IMyGyro>();
List<IMyShipDrill> drills = new List<IMyShipDrill>();
List<MyDetectedEntityInfo> hits = new List<MyDetectedEntityInfo>();
string mode = "MONITOR", last = "Waiting", scan = "Not scanned";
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
 if(cmd=="REFRESH"){Init(); if(mode!="HOLD")mode="MONITOR";}
 if(cmd=="MONITOR" && mode!="HOLD")mode="MONITOR";
 if(cmd=="ARM" && mode!="HOLD")mode="ARMED";
 if(cmd=="RESET" && mode=="HOLD" && rc!=null && rc.GetShipSpeed()<0.2){mode="MONITOR";last="Hold released; enable PAM manually";}
 if(rc==null || pam==null || dock==null || front==null || rear==null || sf==null || sr==null){mode="MONITOR"; Echo("FW NSS 1.1 - BLOCK CHECK");
 Diagnose("Remote",rc); Diagnose("PAM",pam); Diagnose("Dock",dock);
 Diagnose("Front camera",front); Diagnose("Rear camera",rear);
 Diagnose("Front sensor",sf); Diagnose("Rear sensor",sr); return;}
 if(cmd=="BRAKE") Brake("Manual brake");
 if(mode=="HOLD"){Hold();Report(0,0,"HOLD");return;}
 Vector3D v=rc.GetShipVelocities().LinearVelocity; double speed=v.Length();
 if(dock.Status==MyShipConnectorStatus.Connected){Report(speed,0,"DOCKED");return;}
 bool mining=false; foreach(var d in drills) if(d.Enabled && d.IsWorking) mining=true;
 if(speed<0.5 || mining){Report(speed,0,mining?"DRILLS ON - bypass":"Stationary");return;}
 Vector3D dir=v/speed;
 double force=0; foreach(var t in thr) if(t.IsWorking) force+=Math.Max(0,Vector3D.Dot(t.WorldMatrix.Backward,-dir))*t.MaxEffectiveThrust;
 double mass=rc.CalculateShipMass().PhysicalMass;
 double accel=mass>0?force/mass:0;
 double stop=accel>0.01?speed*speed/(2*accel):10000;
 double range=Math.Max(15,stop+speed*2+10);
 IMyCameraBlock cam=Vector3D.Dot(front.WorldMatrix.Forward,dir)>Vector3D.Dot(rear.WorldMatrix.Forward,dir)?front:rear;
 IMySensorBlock sensor=cam==front?sf:sr;
 bool aligned=Vector3D.Dot(cam.WorldMatrix.Forward,dir)>0.97;
 bool danger=false; string why="";
 if(aligned && cam.IsWorking && cam.CanScan(range)){
 var hit=cam.Raycast(range); scan="Clear ray";
 if(!hit.IsEmpty() && hit.EntityId!=Me.CubeGrid.EntityId){scan=hit.Name;danger=true;why="Ray: "+hit.Name;}
 } else scan=aligned?"Ray charging/unavailable":"Lateral motion - blind";
 if(aligned && sensor.IsWorking){hits.Clear();sensor.DetectedEntities(hits);foreach(var h in hits){if(h.EntityId!=Me.CubeGrid.EntityId && !h.IsEmpty()){danger=true;why="Sensor: "+h.Name;break;}}}
 // Deliberately only interrupt at cruise speeds; close docking needs manual supervision.
 if(danger){last=why;if(mode=="ARMED" && speed>=3 && dock.Status!=MyShipConnectorStatus.Connectable)Brake(why);}
 Report(speed,stop,danger?"OBSTACLE":scan);
}
void Brake(string why){
 if(pam!=null){pam.TryRun("STOP");pam.Enabled=false;}
 mode="HOLD";last=why;Hold();
}
void Hold(){
 if(pam!=null)pam.Enabled=false;
 foreach(var t in thr)t.ThrustOverridePercentage=0;
 foreach(var g in gyros)g.GyroOverride=false;
 foreach(var d in drills)d.Enabled=false;
 if(rc!=null){rc.SetAutoPilotEnabled(false);rc.DampenersOverride=true;}
}
void Report(double speed,double stop,string state){
 string s="FW // NSS v1.1\nMODE: "+mode+"\nSTATE: "+state+"\nSPEED: "+speed.ToString("0.0")+" m/s\nEST STOP: "+stop.ToString("0.0")+" m\nLAST: "+last;
 Echo(s); var lcd=Me.GetSurface(0);lcd.ContentType=ContentType.TEXT_AND_IMAGE;lcd.FontSize=0.7f;lcd.WriteText(s);
}
