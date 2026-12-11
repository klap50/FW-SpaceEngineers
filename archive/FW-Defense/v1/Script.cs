// FW TDS v1.0 - Space Engineers vanilla in-game script
const string LCD = "Defense!LCD!";
string mode = "SAFE";
bool initialized = false;
readonly List<IMyLargeTurretBase> turrets = new List<IMyLargeTurretBase>();
readonly List<IMyTextPanel> screens = new List<IMyTextPanel>();
readonly List<string> groups = new List<string>();
readonly List<MyInventoryItem> items = new List<MyInventoryItem>();
readonly HashSet<long> known = new HashSet<long>();
readonly HashSet<long> contacts = new HashSet<long>();
readonly string[] names = {"GATLING", "INTERIOR", "AUTOCANNON", "MISSILE", "ASSAULT", "ARTILLERY", "OTHER"};
readonly Color cyan = new Color(56,207,238), green = new Color(85,223,157), amber = new Color(229,187,105), red = new Color(239,100,100), muted = new Color(145,173,190), bg = new Color(5,14,22);
string message = "Awaiting operator command";
int errors;
public Program() { Runtime.UpdateFrequency = UpdateFrequency.Update100; }
int Kind(IMyLargeTurretBase t) {
    string s = t.BlockDefinition.SubtypeId.ToLowerInvariant();
    if(s.Contains("gatling")) return 0;
    if(s.Contains("interior")) return 1;
    if(s.Contains("autocannon") || s.Contains("autocanon")) return 2;
    if(s.Contains("missile") || s.Contains("rocket")) return 3;
    if(s.Contains("assault") || s.Contains("mediumcalibre")) return 4;
    if(s.Contains("artillery") || s.Contains("largecalibre")) return 5;
    return 6;
}
public void Main(string argument, UpdateType updateSource) {
    turrets.Clear(); screens.Clear();
    GridTerminalSystem.GetBlocksOfType(turrets,t=>t.IsSameConstructAs(Me));
    GridTerminalSystem.GetBlocksOfType(screens,t=>t.IsSameConstructAs(Me) && t.CustomName==LCD);
    string cmd = (argument ?? "").Trim().ToUpperInvariant();
    bool apply = !initialized;
    if(cmd=="SAFE" || cmd=="DEFENSE" || cmd=="COMBAT" || cmd=="DISARM" || cmd=="DISABLE" || cmd=="POWER" || cmd=="AUTO") { mode=cmd; apply=true; message="Profile: "+mode; }
    else if(cmd=="REFRESH") { apply=true; message="Profile reapplied"; }
    else if(cmd!="" && cmd!="STATUS") message="Unknown command: "+cmd;
    if(apply) errors=0;
    foreach(var t in turrets) {
        if(apply || !known.Contains(t.EntityId)) {
            try { Configure(t); known.Add(t.EntityId); }
            catch { errors++; try { t.Enabled=false; } catch {} }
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
        if(t.HasInventory) { items.Clear(); t.GetInventory().GetItems(items); foreach(var item in items) if(item.Type.TypeId=="MyObjectBuilder_AmmoMagazine") ammo[k]+=(double)item.Amount; }
    }
    foreach(var lcd in screens) Draw(lcd,total,online,locked,ammo);
    Echo("FW TDS | "+mode+"\nTurrets: "+turrets.Count+" | LCD: "+screens.Count+"\nErrors: "+errors+"\nSAFE DEFENSE COMBAT DISARM DISABLE POWER AUTO REFRESH STATUS");
}
void Configure(IMyLargeTurretBase t) {
    if(mode=="SAFE") { t.Enabled=false; return; }
    t.Enabled=false;
    int k=Kind(t);
    bool point = k==0;
    bool interior = k==1;
    bool defense = mode=="DEFENSE";
    t.ResetTargetingToDefault();
    t.TargetEnemies=true; t.TargetNeutrals=false;
    t.TargetMissiles=point; t.TargetMeteors=point;
    t.TargetCharacters=interior && !defense;
    t.TargetSmallGrids=!point && !interior && (!defense || k==2);
    t.TargetLargeGrids=!point && !interior && !defense && (mode!="AUTO" || k!=2);
    t.TargetStations=!point && !interior && !defense && (mode!="AUTO" || k!=2);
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
        if(!found) { errors++; return; }
    }
    t.Enabled=!defense || point || k==2;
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
        for(int i=0;i<7;i++) {
            if(total[i]==0) continue;
            Txt(f,o,scale,names[i],24,y,.78f,cyan);
            Txt(f,o,scale,online[i]+" / "+total[i],340,y,.78f,online[i]==total[i]?green:amber);
            Txt(f,o,scale,locked[i].ToString(),510,y,.78f,locked[i]>0?amber:muted);
            Txt(f,o,scale,ammo[i].ToString("0"),660,y,.78f,ammo[i]>0?green:red);
            y+=36;
        }
        if(turrets.Count==0) Txt(f,o,scale,"NO VANILLA TURRETS FOUND",24,120,.85f,amber);
        Rect(f,o,scale,450,373,850,2,muted);
        Txt(f,o,scale,"CONTACTS: "+contacts.Count+"    CONFIG ERRORS: "+errors,24,382,.72f,errors>0?red:cyan);
        Txt(f,o,scale,"FW CORP // TDS v1.0",24,418,.62f,muted);
        Txt(f,o,scale,"LOCAL TURRET DATA",650,418,.55f,muted);
    }
}
void Txt(MySpriteDrawFrame f,Vector2 o,float s,string text,float x,float y,float font,Color color) {
    var sprite=MySprite.CreateText(text,"Debug",color,font*s,TextAlignment.LEFT);
    sprite.Position=o+new Vector2(x,y)*s; f.Add(sprite);
}
void Rect(MySpriteDrawFrame f,Vector2 o,float s,float x,float y,float w,float h,Color color) {
    f.Add(new MySprite(SpriteType.TEXTURE,"SquareSimple",o+new Vector2(x,y)*s,new Vector2(w,h)*s,color));
}
