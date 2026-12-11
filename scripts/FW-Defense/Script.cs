// FW TDS v1.2 - Space Engineers vanilla in-game script
const string LCD = "Defense!LCD!";
string mode = "COMBAT";
bool initialized = false;
readonly List<IMyLargeTurretBase> turrets = new List<IMyLargeTurretBase>();
readonly List<IMyTextPanel> screens = new List<IMyTextPanel>();
readonly List<string> groups = new List<string>();
readonly List<MyInventoryItem> items = new List<MyInventoryItem>();
readonly HashSet<long> known = new HashSet<long>();
readonly HashSet<long> contacts = new HashSet<long>();
readonly string[] names = {"GATLING", "INTERIOR", "AUTOCANNON", "MISSILE", "ASSAULT", "ARTILLERY", "OTHER"};
readonly Color cyan = new Color(56,207,238), green = new Color(85,223,157), amber = new Color(229,187,105), red = new Color(239,100,100), muted = new Color(145,173,190), bg = new Color(5,14,22);
string message = "Combat profile ready";
int errors;
int page=0;
readonly List<string> events = new List<string>();
readonly Dictionary<long,string> lastState = new Dictionary<long,string>();
void Log(string line) { events.Add(line); if(events.Count>20) events.RemoveAt(0); }
string Short(string s,int n) { return s.Length>n?s.Substring(0,n-1)+"~":s; }
double Ammo(IMyLargeTurretBase t) { double a=0; if(t.HasInventory) { items.Clear(); t.GetInventory().GetItems(items); foreach(var i in items) if(i.Type.TypeId=="MyObjectBuilder_AmmoMagazine") a+=(double)i.Amount; } return a; }
public Program() { if(Storage=="SAFE" || Storage=="AUTO" || Storage=="DEFENSE" || Storage=="COMBAT" || Storage=="DISARM" || Storage=="DISABLE" || Storage=="POWER") mode=Storage; Runtime.UpdateFrequency = UpdateFrequency.Update100; }
public void Save() { Storage=mode; }
int Kind(IMyLargeTurretBase t) {
    string s = t.BlockDefinition.SubtypeId.ToLowerInvariant();
    string type = t.BlockDefinition.TypeIdString.ToLowerInvariant();
    if(s.Contains("gatling")) return 0;
    if(s.Contains("interior")) return 1;
    if(s.Contains("autocannon") || s.Contains("autocanon")) return 2;
    if(s.Contains("missile") || s.Contains("rocket")) return 3;
    if(s.Contains("assault") || s.Contains("mediumcalibre")) return 4;
    if(s.Contains("artillery") || s.Contains("largecalibre")) return 5;
    if(type.Contains("largegatlingturret")) return 0;
    if(type.Contains("largemissileturret")) return 3;
    if(type.Contains("interiorturret")) return 1;
    return 6;
}
public void Main(string argument, UpdateType updateSource) {
    turrets.Clear(); screens.Clear();
    GridTerminalSystem.GetBlocksOfType(turrets,t=>t.IsSameConstructAs(Me));
    GridTerminalSystem.GetBlocksOfType(screens,t=>t.IsSameConstructAs(Me) && t.CustomName==LCD);
    string cmd = (argument ?? "").Trim().ToUpperInvariant();
    bool apply = !initialized;
    if(cmd=="SAFE" || cmd=="DEFENSE" || cmd=="COMBAT" || cmd=="DISARM" || cmd=="DISABLE" || cmd=="POWER" || cmd=="AUTO") { mode=cmd; Storage=mode; apply=true; message="Profile: "+mode; }
    else if(cmd=="NEXT") page++;
    else if(cmd=="SUMMARY") page=0;
    else if(cmd=="EVENTS") page=-1;
    else if(cmd=="REFRESH") { apply=true; message="Profile reapplied"; }
    else if(cmd!="" && cmd!="STATUS") message="Unknown command: "+cmd;
    if(apply) errors=0;
    foreach(var t in turrets) {
        if(apply || !known.Contains(t.EntityId)) {
            try { Configure(t); known.Add(t.EntityId); }
            catch { errors++; try { t.Enabled=true; } catch {} }
        }
    }
    initialized=true;
    int[] total=new int[7], online=new int[7], locked=new int[7];
    double[] ammo=new double[7];
    contacts.Clear();
    foreach(var t in turrets) {
        int k=Kind(t); total[k]++;
        if(t.IsWorking) online[k]++;
        if(t.IsWorking && t.HasTarget) { locked[k]++; var e=t.GetTargetedEntity(); if(e.EntityId!=0) contacts.Add(e.EntityId); }
        double a=Ammo(t); ammo[k]+=a;
        string state=(!t.IsFunctional?"DAMAGED":!t.Enabled?"OFF":!t.IsWorking?"NO POWER":a==0?"EMPTY":a<=5?"LOW AMMO":"READY");
        if(t.IsWorking && t.HasTarget) state+=" / TARGET "+t.GetTargetedEntity().EntityId;
        string old; if(!lastState.TryGetValue(t.EntityId,out old) || old!=state) { Log(Short(t.CustomName,25)+": "+state); lastState[t.EntityId]=state; }
    }
    int pages=(turrets.Count+5)/6; if(page>pages) page=0;
    foreach(var lcd in screens) Draw(lcd,total,online,locked,ammo);
    foreach(var t in turrets) Echo(t.CustomName+" | "+t.BlockDefinition.TypeIdString+" / "+t.BlockDefinition.SubtypeId);
    Echo("FW TDS | "+mode+"\nTurrets: "+turrets.Count+" | LCD: "+screens.Count+"\nErrors: "+errors+"\nSAFE DEFENSE COMBAT DISARM DISABLE POWER AUTO REFRESH STATUS NEXT SUMMARY EVENTS");
}
void Configure(IMyLargeTurretBase t) {
    if(mode=="SAFE") { t.Enabled=false; return; }
    t.Enabled=true;
    int k=Kind(t);
    bool point = k==0;
    bool interior = k==1;
    bool defense = mode=="DEFENSE";
    t.ResetTargetingToDefault();
    t.TargetEnemies=true; t.TargetNeutrals=false;
    t.TargetMissiles=point || mode=="COMBAT" || k==6; t.TargetMeteors=point || mode=="COMBAT" || k==6;
    t.TargetCharacters=(interior && !defense) || mode=="COMBAT";
    t.TargetSmallGrids=mode=="COMBAT" || k==6 || (!point && !interior && (!defense || k==2));
    t.TargetLargeGrids=mode=="COMBAT" || k==6 || (!point && !interior && !defense && (mode!="AUTO" || k!=2));
    t.TargetStations=mode=="COMBAT" || k==6 || (!point && !interior && !defense && (mode!="AUTO" || k!=2));
    string group = "";
    if(!point && !interior && !defense) {
        if(mode=="DISARM" || (mode=="AUTO" && k>=3)) group="Weapons";
        else if(mode=="DISABLE") group="Propulsion";
        else if(mode=="POWER") group="PowerSystems";
    }
    if(group!="") {
        groups.Clear(); t.GetTargetingGroups(groups);
        bool found=false;
        foreach(string g in groups) if(string.Equals(g,group,StringComparison.OrdinalIgnoreCase)) { t.SetTargetingGroup(g); found=true; break; }
        if(!found) { errors++; }
    }
    t.Enabled=true;
}
void Draw(IMyTextPanel lcd,int[] total,int[] online,int[] locked,double[] ammo) {
    lcd.ContentType=ContentType.SCRIPT; lcd.Script=""; lcd.ScriptBackgroundColor=bg;
    Vector2 size=lcd.SurfaceSize, origin=(lcd.TextureSize-size)/2f;
    float scale=Math.Min(size.X/900f,size.Y/450f);
    Vector2 o=origin+(size-new Vector2(900,450)*scale)/2f;
    using(var f=lcd.DrawFrame()) {
        Rect(f,o,scale,450,225,900,450,bg);
        Txt(f,o,scale,"FW // TACTICAL DEFENSE",24,12,1.05f,amber);
        Txt(f,o,scale,mode,690,12,1.05f,mode=="SAFE"?green:amber);
        Rect(f,o,scale,450,60,850,2,muted);
        Txt(f,o,scale,"TURRET TYPE",24,72,.65f,muted);
        Txt(f,o,scale,"ONLINE",340,72,.65f,muted);
        Txt(f,o,scale,"LOCKS",510,72,.65f,muted);
        Txt(f,o,scale,"MAGAZINES",660,72,.65f,muted);
        int y=108;
        if(page==-1) {
            Rect(f,o,scale,450,220,850,290,bg);
            Txt(f,o,scale,"RECENT EVENTS (SESSION)",24,76,.7f,amber);
            for(int j=events.Count-1;j>=Math.Max(0,events.Count-7);j--) { Txt(f,o,scale,Short(events[j],65),24,y,.65f,cyan); y+=35; }
        } else if(page>0) {
            Rect(f,o,scale,450,220,850,290,bg);
            Txt(f,o,scale,"TURRET / STATE / MAGAZINES",24,76,.7f,muted);
            for(int j=(page-1)*6;j<Math.Min(page*6,turrets.Count);j++) { var t=turrets[j]; double a=Ammo(t); string st=!t.IsFunctional?"DAMAGED":!t.Enabled?"OFF":!t.IsWorking?"NO POWER":t.HasTarget?"LOCK": "READY"; Txt(f,o,scale,Short(t.CustomName,25),24,y,.65f,cyan); Txt(f,o,scale,st,470,y,.65f,t.IsWorking?green:amber); Txt(f,o,scale,a.ToString("0"),740,y,.65f,a<=5?red:green); y+=38; }
        } else {
        for(int i=0;i<7;i++) {
            if(total[i]==0) continue;
            Txt(f,o,scale,names[i],24,y,.78f,cyan);
            Txt(f,o,scale,online[i]+" / "+total[i],340,y,.78f,online[i]==total[i]?green:amber);
            Txt(f,o,scale,locked[i].ToString(),510,y,.78f,locked[i]>0?amber:muted);
            Txt(f,o,scale,ammo[i].ToString("0"),660,y,.78f,ammo[i]>0?green:red);
            y+=36;
        }
        if(turrets.Count==0) Txt(f,o,scale,"NO VANILLA TURRETS FOUND",24,120,.85f,amber);
        }
        Rect(f,o,scale,450,373,850,2,muted);
        Txt(f,o,scale,"CONTACTS: "+contacts.Count+"    CONFIG ERRORS: "+errors,24,382,.72f,errors>0?red:cyan);
        Txt(f,o,scale,"FW CORP // TDS v1.2",24,418,.62f,muted);
        Txt(f,o,scale,"PAGE "+page+" / NEXT",650,418,.55f,muted);
    }
}
void Txt(MySpriteDrawFrame f,Vector2 o,float s,string text,float x,float y,float font,Color color) {
    var sprite=MySprite.CreateText(text,"Debug",color,font*s,TextAlignment.LEFT);
    sprite.Position=o+new Vector2(x,y)*s; f.Add(sprite);
}
void Rect(MySpriteDrawFrame f,Vector2 o,float s,float x,float y,float w,float h,Color color) {
    f.Add(new MySprite(SpriteType.TEXTURE,"SquareSimple",o+new Vector2(x,y)*s,new Vector2(w,h)*s,color));
}
