// FW DDS v0.2 - telemetry only, no flight control.
const string Channel="FW.DDS.1";
long seq;
List<IMyShipConnector> ports=new List<IMyShipConnector>();
List<IMyTextPanel> panels=new List<IMyTextPanel>();
public Program(){Runtime.UpdateFrequency=UpdateFrequency.Update10;}
public void Main(string argument, UpdateType source){
 ports.Clear(); panels.Clear();
 GridTerminalSystem.GetBlocksOfType(ports,b=>b.CubeGrid==Me.CubeGrid && b.CustomName.StartsWith("FW-Dock-",StringComparison.OrdinalIgnoreCase));
 GridTerminalSystem.GetBlocksOfType(panels,b=>b.CubeGrid==Me.CubeGrid && b.CustomName=="Docking!LCD!");
 var s=new StringBuilder("FW // DDS v0.2\nBEACON / TELEMETRY ONLY\n");
 foreach(var p in ports){
  if(!p.IsWorking){s.AppendLine(p.CustomName+" OFFLINE");continue;}
  var m=p.WorldMatrix;
  var packet=new MyTuple<string,long,long,Vector3D,Vector3D,Vector3D>(p.CustomName,p.EntityId,++seq,p.GetPosition(),m.Forward,m.Up);
  IGC.SendBroadcastMessage(Channel,packet,TransmissionDistance.TransmissionDistanceMax);
  if(p.Status!=MyShipConnectorStatus.Connected){
   var v2=new MyTuple<string,long,long,Vector3D,Vector3D,Vector3D>(p.CustomName,p.EntityId,p.CubeGrid.EntityId,p.GetPosition(),m.Forward,m.Up);
   IGC.SendBroadcastMessage("FW.DDS.2",v2,TransmissionDistance.TransmissionDistanceMax);
  }
  s.AppendLine(p.CustomName+" / "+p.Status);
  s.AppendLine("XYZ: "+p.GetPosition().ToString());
  s.AppendLine("TX: "+seq);
 }
 if(ports.Count==0)s.AppendLine("NO FW-Dock-* PORTS");
 Echo(s.ToString());
 foreach(var p in panels){p.ContentType=ContentType.TEXT_AND_IMAGE;p.FontSize=0.7f;p.WriteText(s.ToString());}
}
