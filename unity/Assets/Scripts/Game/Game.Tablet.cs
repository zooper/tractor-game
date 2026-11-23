using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        const string TabletPanel="town-tablet";
        const float DrivewayPay=550;
        int drivewayJob;
        Transform playerTablet;
        Material tabletScreen;
        RenderTexture tabletTexture;
        string tabletPage="Kvarnby", tabletRendered;
        void ReleaseTablet()
        {
            if(tabletTexture){tabletTexture.Release();Destroy(tabletTexture);}
            if(tabletScreen)Destroy(tabletScreen);
        }
        void UpdateTabletAppearance()
        {
            bool shown=VILLAGE && Hud.I.HasPanel(TabletPanel);
            if(!shown) {if(playerTablet) playerTablet.gameObject.SetActive(false);return;}
            if(!playerTablet)
            {
                playerTablet=Models.Instance("handheld_tablet"); if(!playerTablet) return;
                playerTablet.SetParent(cam.transform,false);
                playerTablet.localPosition=new Vector3(-.40f,-.10f,.48f);
                playerTablet.localRotation=Quaternion.Euler(8,165,-8);
                var pane=FindDeep(playerTablet,"screen");
                if(pane)
                {
                    tabletScreen=Mats.Std(0xffffff,twoSided:true);
                    tabletScreen.SetFloat("_Display",1);
                    Kit.Mesh(new MB().Plane(.204f,.115f).Mesh("Live tablet screen"),tabletScreen,pane,0,0,.002f,false);
                }
            }
            playerTablet.gameObject.SetActive(true);
            string line=tabletPage switch
            {
                "Uppdrag"=>JobSummary(), "Väder"=>$"Pass {shift.n} · {(ActiveSnowfall?"Snöfall":"Uppehåll")}",
                "Butik"=>"Redskap och utrustning",_=>$"Snö {RinkSnow:P0} · Is {IceQuality:P0}"
            };
            string state=tabletPage+line;
            if(tabletScreen && state!=tabletRendered)
            {
                tabletRendered=state;
                tabletTexture=TextTex.Draw(tabletTexture,512,288,new[]{new TextTex.Line(tabletPage,60,.28f),new TextTex.Line(line,37,.65f)},U.Hex(0x102736),U.Hex(0xc7eee2),false);
                tabletScreen.SetTexture("_BaseMap",tabletTexture);
            }
        }
        Vector2 drivewayMouth, drivewayEnd;
        string drivewayAddress;
        float jobScan;
        readonly List<int> drivewayCells=new();
        void BuildTownTablet()
        {
            if(!VILLAGE) return;
            var drives=Json.A(Json.Get(snowData,"drives"));
            if(drives==null || drives.Count==0) return;
            var d=Json.O(drives[0]);
            drivewayMouth=new Vector2(Json.F(Json.Get(d,"x0")),Json.F(Json.Get(d,"z0")));
            drivewayEnd=new Vector2(Json.F(Json.Get(d,"x1")),Json.F(Json.Get(d,"z1")));
            drivewayAddress=Json.S(Json.Get(d,"addr"));
            var axis=(drivewayEnd-drivewayMouth).normalized;
            for(int k=0;k<NV;k++)
            {
                if(kind[k]>=7) continue;
                var v=new Vector2(wx(k%ROW),wz(k/ROW))-drivewayMouth;
                float along=Vector2.Dot(v,axis);
                if(along>1.25f && along<(drivewayEnd-drivewayMouth).magnitude+.1f && Mathf.Abs(axis.x*v.y-axis.y*v.x)<1.35f) drivewayCells.Add(k);
            }
        }
        void UpdateDrivewayJob(float dt)
        {
            if(drivewayJob!=1 || drivewayCells.Count==0) return;
            jobScan-=dt; if(jobScan>0) return; jobScan=.65f;
            foreach(int k in drivewayCells) if(h[k]-gnd[k]>.07f) return;
            drivewayJob=2;
            var p=Profile.Load();
            const string receipt="kvarnby-first-driveway-paid";
            if(!p.owned.Contains(receipt)) { p.owned.Add(receipt);p.wallet+=DrivewayPay;Profile.Write(p); }
            Toast($"Uppfarten klar · {kr(DrivewayPay)}",2.5f); Save.Write(this);
        }
        string IceSummary()=> $"Snötäckt: {RinkSnow:P0} · iskvalitet: {IceQuality:P0}";
        string JobSummary()=>drivewayJob==0?"En ny förfrågan":drivewayJob==1?"Röj hela uppfarten":"Uppfarten klar";
        void OpenTablet()
        {
            if(!VILLAGE) return;
            tabletPage="Kvarnby";
            var weather=SnowForecast(shift.n);
            string outlook=weather.intensity==0?"Uppehåll hela passet":ActiveSnowfall?"Snöar just nu":"Snö väntas under passet";
            Hud.I.Panel(TabletPanel,"Kvarnby",new[]{IceSummary(),JobSummary(),outlook},null,
                ("Isbanan",TabletRink,true),("Uppdrag",TabletJob,false),("Väder",TabletWeather,false),("Butik",TabletShop,false),("Stäng",()=>{},false));
        }
        void TabletRink()
        {
            tabletPage="Isbanan";
            Hud.I.Panel(TabletPanel,"Isbanan",new[]{IceSummary(),RinkSnow>=.12f?"Behöver röjas":"Ingen röjning behövs",IceQuality<.70f?"Behöver spolas":"Isen behöver inte spolas"},null,("Tillbaka",OpenTablet,true),("Stäng",()=>{},false));
        }
        void TabletWeather()
        {
            tabletPage="Väder";
            var rows=new List<(string,string)>();
            string Clock(int m)=>$"{m/60:00}:{m%60:00}";
            for(int i=0;i<4;i++)
            {
                int pass=shift.n+i;
                var f=SnowForecast(pass);
                rows.Add(($"Pass {pass}",f.intensity==0?"Uppehåll hela passet":$"{Clock(f.start)}–{Clock(f.end)} · {(f.intensity>=.8f?"kraftigt snöfall":"lätt snöfall")}"));
            }
            Hud.I.Panel(TabletPanel,"Väderprognos",null,rows,("Tillbaka",OpenTablet,true),("Stäng",()=>{},false));
        }
        const string WideSaltRotor="wide-salt-rotor";
        const float WideSaltPrice=1350;
        void TabletShop()
        {
            tabletPage="Butik";
            bool owned=Profile.Owns(WideSaltRotor);
            Hud.I.Panel(TabletPanel,"Redskapsbutik",new[]{"Bredspridare · ökar saltbilens spridningsbredd till 13 m",owned?"Monterad":$"Pris: {kr(WideSaltPrice)} · Saldo: {kr(Profile.Wallet)}"},null,
                (owned?"Tillbaka":"Köp bredspridare",owned?(System.Action)OpenTablet:()=>{
                    if(!BuyWideSaltRotor()) Toast("Inte tillräckligt med pengar");
                    TabletShop();
                },true),("Stäng",()=>{},false));
        }
        bool BuyWideSaltRotor()
        {
            var p=Profile.Load();
            if(p.owned.Contains(WideSaltRotor) || p.wallet<WideSaltPrice) return false;
            p.wallet-=WideSaltPrice;p.owned.Add(WideSaltRotor);Profile.Write(p);
            return true;
        }
        void TabletJob()
        {
            tabletPage="Uppdrag";
            var lines=new[]{drivewayAddress,JobSummary(),$"Ersättning: {kr(DrivewayPay)}"};
            if(drivewayJob==0) Hud.I.Panel(TabletPanel,"Uppdrag",lines,null,
                ("Ta uppdraget",()=>{drivewayJob=1;Save.Write(this);TabletJob();},true),("Tillbaka",OpenTablet,false));
            else Hud.I.Panel(TabletPanel,"Uppdrag",lines,null,("Tillbaka",OpenTablet,true));
        }
    }
}