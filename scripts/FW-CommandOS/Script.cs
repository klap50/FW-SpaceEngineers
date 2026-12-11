// FW COMMAND OS 2.0 | Space Engineers programmable block
// Paste into editor or import as local Script.cs. Read-only telemetry.
readonly Color bg = new Color(5,14,22), cyan = new Color(56,207,238), green = new Color(85,223,157), amber = new Color(213,179,106), red = new Color(245,90,90), muted = new Color(145,173,190), track = new Color(32,51,62);
readonly List<IMyTerminalBlock> blocks = new List<IMyTerminalBlock>();
readonly List<MyInventoryItem> items = new List<MyInventoryItem>();
readonly List<string> alerts = new List<string>();
readonly List<float> history = new List<float>();
float scale; Vector2 origin;
float stored, capacity, input, output, solar, solarMax, nuclear, nuclearMax, hydrogen, hydrogenMax, other, otherMax;
float hCap,hFill,oCap,oFill; double used, maxVol, ore, ingot, components, ice, uranium;
int batteries, hTanks, oTanks, unknownTanks, gens, gensWorking, cargos, faults, disabled, offline;
float load, batteryPct, cargoPct, hPct, oPct;
public Program() { Runtime.UpdateFrequency = UpdateFrequency.Update100; }
public void Main(string argument, UpdateType updateSource) {
    Scan();
    history.Add(load); if(history.Count>60) history.RemoveAt(0);
    int screens=0;
    foreach(var b in blocks) {
        var lcd=b as IMyTextPanel;
        if(lcd==null || !lcd.IsWorking) continue;
        string n=lcd.CustomName;
        int page=n=="Energy!LCD!"?1:n=="Hydrogen!LCD!"?2:n=="Cargo!LCD!"?3:n=="Alerts!LCD!"?4:0;
        if(page==0) continue;
        Draw(lcd,page); screens++;
    }
    Echo("FW COMMAND OS 2.0\nLCD online: "+screens+"\nBlocks: "+blocks.Count+"\nAlerts: "+alerts.Count+"\nInstructions: "+Runtime.CurrentInstructionCount);
}
void Scan() {
    blocks.Clear(); GridTerminalSystem.GetBlocksOfType<IMyTerminalBlock>(blocks,b=>b.IsSameConstructAs(Me));
    stored=capacity=input=output=solar=solarMax=nuclear=nuclearMax=hydrogen=hydrogenMax=other=otherMax=0;
    hCap=hFill=oCap=oFill=0; used=maxVol=ore=ingot=components=ice=uranium=0;
    batteries=hTanks=oTanks=unknownTanks=gens=gensWorking=cargos=faults=disabled=offline=0; alerts.Clear();
    foreach(var b in blocks) {
        var f=b as IMyFunctionalBlock;
        if(!b.IsFunctional) { faults++; }
        else if(f!=null && !f.Enabled) disabled++;
        else if(f!=null && !f.IsWorking) offline++;
        var bat=b as IMyBatteryBlock;
        var p=b as IMyPowerProducer;
        if(bat!=null) { batteries++; stored+=bat.CurrentStoredPower; capacity+=bat.MaxStoredPower; input+=bat.CurrentInput; output+=bat.CurrentOutput; }
        else if(p!=null) {
            string id=p.BlockDefinition.SubtypeId.ToLowerInvariant();
            if(p is IMySolarPanel) { solar+=p.CurrentOutput; solarMax+=p.MaxOutput; }
            else if(p is IMyReactor) { nuclear+=p.CurrentOutput; nuclearMax+=p.MaxOutput; }
            else if(id.Contains("hydrogenengine")) { hydrogen+=p.CurrentOutput; hydrogenMax+=p.MaxOutput; }
            else { other+=p.CurrentOutput; otherMax+=p.MaxOutput; }
        }
        var tank=b as IMyGasTank;
        if(tank!=null) {
            string id=tank.BlockDefinition.SubtypeId.ToLowerInvariant();
            if(id.Contains("hydrogen")) { hTanks++; hCap+=tank.Capacity; hFill+=(float)(tank.Capacity*tank.FilledRatio); }
            else if(id.Contains("oxygen") || id=="") { oTanks++; oCap+=tank.Capacity; oFill+=(float)(tank.Capacity*tank.FilledRatio); }
            else unknownTanks++;
        }
        var gen=b as IMyGasGenerator;
        if(gen!=null) { gens++; if(gen.IsWorking) gensWorking++; }
        if(b is IMyCargoContainer) {
            cargos++;
            for(int i=0;i<b.InventoryCount;i++) {
                var inv=b.GetInventory(i); used+=(double)inv.CurrentVolume; maxVol+=(double)inv.MaxVolume;
                items.Clear(); inv.GetItems(items);
                foreach(var item in items) {
                    string type=item.Type.TypeId.ToString(), sub=item.Type.SubtypeId.ToString(); double amount=(double)item.Amount;
                    if(type=="MyObjectBuilder_Ore") { ore+=amount; if(sub=="Ice") ice+=amount; }
                    else if(type=="MyObjectBuilder_Ingot") { ingot+=amount; if(sub=="Uranium") uranium+=amount; }
                    else if(type=="MyObjectBuilder_Component") components+=amount;
                }
            }
        }
    }
    batteryPct=Pct(stored,capacity); hPct=Pct(hFill,hCap); oPct=Pct(oFill,oCap); cargoPct=Pct(used,maxVol);
    load=Math.Max(0,solar+nuclear+hydrogen+other+output-input);
    if(batteries==0) alerts.Add("NO BATTERIES DETECTED"); else if(batteryPct<30) alerts.Add("BATTERY RESERVE LOW");
    if(hTanks>0 && hPct<20) alerts.Add("HYDROGEN RESERVE LOW");
    if(oTanks>0 && oPct<20) alerts.Add("OXYGEN RESERVE LOW");
    if(cargos>0 && cargoPct>90) alerts.Add("CARGO CAPACITY HIGH");
    if(faults>0) alerts.Add(faults+" NONFUNCTIONAL BLOCKS");
    if(unknownTanks>0) alerts.Add(unknownTanks+" UNCLASSIFIED GAS TANKS");
    foreach(var b in blocks) if(!b.IsFunctional && alerts.Count<8) alerts.Add("- "+b.CustomName);
}
float Pct(double v,double m) { return m>0?(float)Math.Max(0,Math.Min(100,100*v/m)):0; }
string F(double v) { return v.ToString("0.00"); }
string Amount(double v) { return v>=1000?F(v/1000)+" t":F(v)+" kg"; }
Color Level(float p) { return p<15?red:p<30?amber:green; }
void Draw(IMyTextPanel lcd,int page) {
    lcd.ContentType=ContentType.SCRIPT; lcd.Script=""; lcd.ScriptBackgroundColor=bg;
    Vector2 size=lcd.SurfaceSize; scale=Math.Min(size.X/1000f,size.Y/500f);
    origin=(lcd.TextureSize-size)/2f+(size-new Vector2(1000,500)*scale)/2f;
    using(var frame=lcd.DrawFrame()) {
        Rect(frame,0,0,1000,500,bg);
        string name=page==1?"ENERGY CONTROL":page==2?"LIFE SUPPORT":page==3?"CARGO CONTROL":"SYSTEM ALERTS";
        Color accent=page==3||page==4?amber:cyan;
        Text(frame,"FW // "+name,26,16,1.35f,accent);
        Text(frame,"0"+page+" / 04",970,23,0.8f,muted,TextAlignment.RIGHT);
        Rect(frame,26,65,948,2,track);
        if(page==1) Energy(frame); else if(page==2) Gas(frame); else if(page==3) Cargo(frame); else Alert(frame);
        Rect(frame,26,458,948,2,track);
        Text(frame,"FW CORP  /  COMMAND OS v2.0",26,468,0.7f,muted);
        Text(frame,"LIVE TELEMETRY",970,468,0.7f,green,TextAlignment.RIGHT);
    }
}
void Text(MySpriteDrawFrame f,string s,float x,float y,float sz,Color c,TextAlignment align=TextAlignment.LEFT) {
    f.Add(new MySprite(SpriteType.TEXT,s,origin+new Vector2(x,y)*scale,null,c,"Debug",align,sz*scale));
}
void Rect(MySpriteDrawFrame f,float x,float y,float w,float h,Color c) {
    f.Add(new MySprite(SpriteType.TEXTURE,"SquareSimple",origin+new Vector2(x+w/2,y+h/2)*scale,new Vector2(w,h)*scale,c));
}
void Bar(MySpriteDrawFrame f,float x,float y,float w,float h,float pct,Color c) {
    Rect(f,x,y,w,h,track); float fill=w*Math.Max(0,Math.Min(100,pct))/100; if(fill>0) Rect(f,x,y,fill,h,c);
}
void Source(MySpriteDrawFrame f,string name,float v,float m,float y) {
    Text(f,name,530,y,0.85f,muted); Text(f,F(v)+" / "+F(m)+" MW",970,y,0.85f,cyan,TextAlignment.RIGHT);
    Bar(f,530,y+30,440,9,Pct(v,m),cyan);
}
void Energy(MySpriteDrawFrame f) {
    Color c=capacity>0?Level(batteryPct):muted;
    Text(f,"BATTERY RESERVE  /  "+batteries+" UNITS",26,82,0.85f,muted);
    Text(f,capacity>0?batteryPct.ToString("0.0")+"%":"N/A",26,108,2.7f,c);
    Text(f,F(stored)+" / "+F(capacity)+" MWh",26,200,1f,c);
    Bar(f,26,237,450,17,batteryPct,c);
    float net=input*0.8f-output;
    string status=capacity<=0?"NO BATTERY":batteryPct>=99.95f?"FULL":net>0.01f?"CHARGING":net< -0.01f?"DISCHARGING":"STABLE";
    Text(f,status,26,267,1.05f,c);
    Text(f,"IN "+F(input)+" MW  /  OUT "+F(output)+" MW",26,306,0.85f,muted);
    string eta=net< -0.01f?"EST. REMAINING: "+F(stored/-net)+" h":net>0.01f&&batteryPct<99.95f?"EST. FULL: "+F((capacity-stored)/net)+" h":"";
    Text(f,eta,26,334,0.85f,muted);
    Text(f,"LOAD EST.  "+F(load)+" MW",26,367,1.1f,cyan);
    float peak=0.1f; foreach(float v in history) peak=Math.Max(peak,v);
    Rect(f,26,410,450,34,track);
    for(int i=0;i<history.Count;i++){float h=32*history[i]/peak; if(h>0) Rect(f,26+i*7.5f,444-h,6,h,cyan);}
    Source(f,"SOLAR",solar,solarMax,82); Source(f,"HYDROGEN",hydrogen,hydrogenMax,139); Source(f,"NUCLEAR",nuclear,nuclearMax,196); Source(f,"OTHER",other,otherMax,253);
    Text(f,"TOTAL GENERATION",530,324,0.9f,muted);
    Text(f,F(solar+hydrogen+nuclear+other)+" MW",530,350,1.9f,cyan);
    Text(f,"AVAILABLE MAX: "+F(solarMax+hydrogenMax+nuclearMax+otherMax)+" MW",530,418,0.8f,muted);
}
void Gas(MySpriteDrawFrame f) {
    GasRow(f,"HYDROGEN",hTanks,hFill,hCap,hPct,26,cyan);
    GasRow(f,"OXYGEN",oTanks,oFill,oCap,oPct,520,green);
    Text(f,"H2/O2 GENERATORS",26,340,1f,muted);
    Text(f,gensWorking+" / "+gens+" WORKING",26,380,1.6f,gensWorking>0?green:muted);
    Text(f,"Tank types: vanilla subtype detection",970,418,0.75f,muted,TextAlignment.RIGHT);
}
void GasRow(MySpriteDrawFrame f,string name,int count,float fill,float cap,float pct,float x,Color accent) {
    Text(f,name+" / "+count+" TANKS",x,86,1f,accent);
    Text(f,count>0?pct.ToString("0.0")+"%":"N/A",x,130,2.8f,count>0?Level(pct):muted);
    Bar(f,x,230,450,22,pct,accent);
    Text(f,F(fill/1000)+" / "+F(cap/1000)+" kL",x,273,1f,muted);
}
void Cargo(MySpriteDrawFrame f) {
    Color c=cargoPct>90?red:amber;
    Text(f,"CARGO CONTAINERS / "+cargos,26,82,0.9f,muted);
    Text(f,cargos>0?cargoPct.ToString("0.0")+"%":"N/A",26,115,2.8f,c);
    Bar(f,26,220,450,22,cargoPct,c);
    Text(f,F(used)+" / "+F(maxVol)+" m3",26,266,1.1f,muted);
    Text(f,"FREE: "+F(Math.Max(0,maxVol-used))+" m3",26,320,1.2f,green);
    Text(f,"CONTAINERS ONLY",26,414,0.8f,muted);
    CargoRow(f,"ORES (INCL. ICE)",Amount(ore),90);
    CargoRow(f,"ICE",Amount(ice),151);
    CargoRow(f,"INGOTS",Amount(ingot),212);
    CargoRow(f,"URANIUM INGOTS",Amount(uranium),273);
    CargoRow(f,"COMPONENTS",components.ToString("0")+" pcs",334);
}
void CargoRow(MySpriteDrawFrame f,string label,string value,float y) {
    Text(f,label,530,y,0.85f,muted); Text(f,value,970,y,1.05f,amber,TextAlignment.RIGHT); Rect(f,530,y+40,440,1,track);
}
void Alert(MySpriteDrawFrame f) {
    Text(f,alerts.Count==0?"NO MONITORED ALERTS":"ATTENTION REQUIRED",26,83,1.8f,alerts.Count==0?green:amber);
    Text(f,"BLOCKS "+blocks.Count+"  /  NONFUNCTIONAL "+faults+"  /  OFF "+disabled+"  /  NOT WORKING "+offline,26,155,0.85f,muted);
    for(int i=0;i<alerts.Count && i<8;i++) {
        string s=alerts[i]; if(s.Length>67) s=s.Substring(0,64)+"...";
        Text(f,s,26,205+i*30,0.85f,amber);
    }
    if(alerts.Count==0) Text(f,"Battery, gas, cargo and functional blocks checked.",26,220,1f,muted);
}
