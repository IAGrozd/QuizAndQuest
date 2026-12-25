using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;
using Random = System.Random;
using Style = BossCombat.Style;

// Offline Monte Carlo model. Each attempt starts at the first wave of one main level.
// No scene, inventory, saves or Unity random state are modified.
public sealed class CampaignBalance
{
    class Spec
    {
        public string role;
        public int hp, dmg, dodge, counter, power, taken, regen, cost, value, duration, escalation;
        public Style? boss;
        public Spec(XElement x, Dictionary<string,XElement> abilities)
        {
            string id = (string)x.Attribute("Id");
            role = (string)x.Element("Class") ?? id.Split('_')[0];
            if (role=="Boss") boss=(Style)Enum.Parse(typeof(Style),id.Substring(5));
            var stats=x.Element("Stats");
            var defense=x.Element("Defense") ?? stats;
            hp=(int)stats.Attribute("MaxHp");
            dmg=(int)stats.Attribute("AttackDamage");
            dodge=(int?)stats.Attribute("DodgeChancePercent")??0;
            counter=(int?)stats.Attribute("CounterChancePercent")??0;
            power=(int)defense.Attribute("CounterDamagePercent");
            taken=(int?)defense.Attribute("DamageTakenPercent")??100;
            regen=(int?)defense.Attribute("ManaRegenOnCounter")??0;
            if (x.Element("SpecialAbility")==null) return;
            var skill=abilities[(string)x.Element("SpecialAbility").Attribute("Id")];
            cost=(int)skill.Element("Cost").Attribute("Mana");
            escalation=(int?)skill.Element("Cost").Attribute("ManaEscalationPerUse")??0;
            value=(int)skill.Element("Effect").Attribute("Value");
            duration=(int)skill.Element("Duration").Attribute("Value");
        }
    }

    class Unit
    {
        public Spec original, s;
        public string Role => s.role;
        public int id,hp,shield,shieldPct,buff,pact,poison,attacks,heals,cd,last;
        public bool revived,used,blocked,stand,cast,shift;
        public float boost=1,threat=1;
        public BossPattern pattern;
        public float Pct => 100f*hp/original.hp;
        public Unit(Spec spec,int slot)
        {
            original=s=spec; hp=s.hp; id=slot;
            if(s.boss.HasValue) pattern=new BossPattern(s.boss.Value);
        }
        public void Heal(int amount) { if(hp>0) hp=Math.Min(original.hp,hp+amount); }
    }

    class Dataset
    {
        public Spec[][][] levels=new Spec[50][][];
        public List<Spec[]> teams=new();
        public float attack,defense;
        public Dataset()
        {
            XElement Read(string file)=>XDocument.Load("Assets/Data/XML/Resources/"+file).Root;
            var items=Read("Items/XML/Items.xml.xml").Elements("Item").ToDictionary(e=>(string)e.Attribute("Id"));
            float Item(string id)=>(float)items[id].Element("Effect").Attribute("Value");
            attack=Item("Item_Damage_1_5x"); defense=Item("Item_IncomingDamage_0_75x");
            var abilities=Read("Abilities/XML/Abilities.xml.xml").Elements("Ability").ToDictionary(e=>(string)e.Attribute("Id"));
            var roles=Read("Heroes/XML/Heroes.xml").Elements("Hero").GroupBy(x=>(string)x.Element("Class"))
                .Select(g=>new Spec(g.First(),abilities)).ToArray();
            foreach(var a in roles) teams.Add(new[]{a,a,a});
            for(int i=0;i<roles.Length;i++)
                for(int j=i+1;j<roles.Length;j++)
                    for(int k=j+1;k<roles.Length;k++) teams.Add(new[]{roles[i],roles[j],roles[k]});
            var foes=Directory.GetFiles("Assets/Data/XML/Resources/Enemies/XML","*.xml")
                .SelectMany(f=>XDocument.Load(f).Root.Elements("Enemy"))
                .ToDictionary(x=>(string)x.Attribute("Id"),x=>new Spec(x,abilities));
            foreach(string path in Directory.GetFiles("Assets/Data/XML/Resources/Levels/XML","*.xml"))
            {
                var zone=XDocument.Load(path).Root;
                foreach(var level in zone.Elements("Level").Where(l=>(int)l.Attribute("Id")<=5))
                {
                    int n=((int)zone.Attribute("MapId")-1)*5+(int)level.Attribute("Id");
                    levels[n-1]=level.Elements("Stage").Select(w=>w.Elements("Enemy")
                        .Select(e=>foes[(string)e.Attribute("Id")]).ToArray()).ToArray();
                }
            }
            if(teams.Count!=42 || levels.Any(l=>l==null || l.Length==0 || l.Any(w=>w.Length==0))
               || levels.Count(l=>l.Last()[0].boss.HasValue)!=10) throw new Exception("Check main-level data");
        }
    }

    readonly Random rng;
    readonly Dataset data;
    readonly int accuracy;
    readonly bool skills,items,knowledge,same,smaller;
    readonly Spec[] party;
    readonly List<Unit> heroes=new(), enemies=new(), targets=new();
    int mana,cap,pacts,attackItems,defenseItems,taunt,repeats;
    Unit tank,previous;
    int turns,casts,spent,usedItems;
    static int Round(float x)=>Mathf.RoundToInt(x);
    bool Correct()=>rng.Next(100)<accuracy;
    CampaignBalance(Dataset data,Spec[] team,int accuracy,string mode,int seed)
    {
        this.data=data; party=team; this.accuracy=accuracy; rng=new Random(seed);
        same=team[0]==team[1]; knowledge=!same && mode!="Mixed";
        skills=mode!="Normals"; smaller=mode=="Smaller"; items=mode=="Standard" || smaller;
    }

    void Hurt(Unit h,int amount,bool half=false)
    {
        if(amount<=0 || h.hp<=0) return;
        if(h.shield>0){h.shield--;amount=Round(amount*(1-h.shieldPct/100f));}
        if(h.Role=="Tank") amount=Round(amount*(1-(tank==h ? .30f:BattleCombatStats.TankArmor)*(half ? .5f:1)));
        h.hp=Math.Max(0,h.hp-amount);
        if(h.hp>0) return;
        if(h.pact>0)
        {
            h.hp=Round(h.original.hp*h.pact/100f);
            h.pact=0; h.revived=true; return;
        }
        if(h==tank){tank=null;taunt=0;}
        heroes.Remove(h);
        cap=100;mana=Math.Min(mana,cap);
    }

    void Hit(Unit e,int amount,int source)
    {
        if(e.Role=="Brute" && source!=0) amount=Round(amount*.85f);
        if(e.pattern!=null) amount=e.pattern.Mitigate(amount,source!=0);
        if(source!=0) e.last=source;
        int dealt=Math.Min(e.hp,amount);
        e.hp-=dealt;
        if(e.pattern!=null) e.hp+=e.pattern.Damaged(e.hp,e.s.hp,source,dealt);
        if(e.hp==0) enemies.Remove(e);
    }

    bool Special(Unit a,Unit weak,Unit foe)
    {
        var s=a.s;
        int cost=s.cost+pacts*s.escalation;
        if(!skills || mana<cost) return false;
        Unit copy=null;
        if(a.Role=="Druid") foreach(var h in heroes)
            if(h.Role=="Assassin" || (h.Role=="Mage" && enemies.Count>=2) || (h.Role=="Tank" && a.Pct<60))
                copy=h;
        bool wild=a.Role=="Druid" && !a.cast && !heroes.Exists(h=>h.original.role!="Druid");
        bool use=a.Role switch {
            "Healer"=>weak.Pct<=57,
            "Hero"=>weak.Pct<35 && weak.shield==0 && !a.cast && foe.hp>22,
            "Tank"=>weak!=a && weak.Pct<42 && a.Pct>55 && tank==null && !a.cast,
            "Assassin"=>foe.hp>35 && !foe.blocked && (foe.pattern!=null || foe.attacks%3==2),
            "Mage"=>heroes.Count==3 && !a.cast && enemies.Count>=3 && heroes.All(h=>h.buff==0),
            "Undead"=>weak.Pct<=45 && weak.pact==0 && !weak.revived,
            "Druid"=>wild || copy!=null && enemies.Sum(e=>e.hp)>100,
            _=>false
        };
        if(!use) return false;
        mana-=cost;spent+=cost;casts++;
        if(!Correct()) return true;
        a.cast=true;
        switch(a.Role)
        {
            case "Healer": weak.Heal(Round(weak.original.hp*s.value/100f));a.threat=1.3f;break;
            case "Hero": weak.shield=s.duration; weak.shieldPct=s.value;break;
            case "Tank": tank=a;taunt=s.duration;break;
            case "Assassin": foe.blocked=true; Hit(foe,s.dmg,a.id);break;
            case "Mage": foreach(var h in heroes) h.buff=s.value;break;
            case "Undead": weak.pact=s.value; pacts++; break;
            case "Druid":
                if(wild) Hit(foe,Round(s.dmg*BattleCombatStats.WildStrikePercent/100f),a.id);
                else { a.s=copy.s; a.cast=false; a.shift=true; }
                break;
        }
        return true;
    }

    // Focus Shamans, then finish the weakest enemy. Resolve group hits before counters.
    static int Priority(Unit a,Unit b)=>((a.Role=="Shaman"?0:1000)+a.hp).CompareTo((b.Role=="Shaman"?0:1000)+b.hp);
    void HeroTurn(Unit a)
    {
        turns++;a.threat=1;
        Unit weak=heroes[0];
        foreach(var h in heroes) if(h.Pct<weak.Pct) weak=h;
        targets.Clear();targets.AddRange(enemies);targets.Sort(Priority);
        if(Special(a,weak,targets[0])) return;
        int bonus=a.buff+(same && heroes.Count==3?PartySynergy.DamageBonus:0); a.buff=0;
        if(a.shift){bonus+=BattleCombatStats.ShapeshiftBonus;a.shift=false;}
        int count=a.Role=="Mage"?Math.Min(3,enemies.Count):1;
        if(a.boost==1 && attackItems>0 && (targets[0].pattern!=null || count>=2 || a.Role=="Assassin" && targets[0].hp>35 || enemies.Count>=3))
        {attackItems--;usedItems++;a.boost=data.attack;}
        if(!Correct()) return;
        int dmg=a.s.dmg;
        if(a.Role=="Mage") dmg-=4*(count-1);
        if(a.Role=="Assassin" && rng.Next(100)<20) dmg=Mathf.CeilToInt(dmg*1.5f);
        dmg=Round(dmg*(1+bonus/100f)*a.boost);a.boost=1;
        if(a.Role=="Healer") weak.Heal(5);
        if(count>1) a.threat=1.2f;
        int counters=0;
        for(int i=0;i<count;i++)
        {
            var e=targets[i];
            if(a.Role=="Undead") e.poison=3;
            bool dodge=rng.Next(100)<e.s.dodge;
            Hit(e,dodge?Round(dmg*(e.Role=="Trickster" ? .25f:.5f)):dmg,a.id);
            if(!dodge && e.hp>0 && rng.Next(100)<e.s.counter)
                targets[counters++]=e;
        }
        for(int i=0;i<counters && a.hp>0;i++)
        {
            var e=targets[i]; Hurt(a,Round(e.s.dmg*e.s.power/100f));
        }
    }

    readonly float[] weights=new float[3];
    Unit Choose(Unit e,bool ambush)
    {
        if(tank!=null) return tank;
        if(heroes.Count==1) return heroes[0];
        float low=100, total=0;
        int maxHp=0,power=0,top=0;
        var p=e.pattern;
        foreach(var h in heroes)
        {
            low=Math.Min(low,h.Pct);maxHp=Math.Max(maxHp,h.hp);
            power=Math.Max(power,h.s.dmg);
            if(p!=null) top=Math.Max(top,p.Contribution(h.id));
        }
        for(int i=0;i<heroes.Count;i++)
        {
            var h=heroes[i];
            weights[i]=p!=null?p.Weight(h.id,h.Role,h.Pct,h.s.dmg==power,h.hp==maxHp,top>0 && top==p.Contribution(h.id))
                :ambush && h.Pct>low?0:EnemyTactics.Weight(e.Role,h.Role,h.Pct,h==previous?repeats:0,e.last==h.id)
                 *h.threat*(h.shield>0 ? .8f:1)*(h.pact>0 ? .9f:1);
            total+=weights[i];
        }
        double roll=rng.NextDouble()*total;
        for(int i=0;i<heroes.Count;i++) if((roll-=weights[i])<0)return heroes[i];
        return heroes[heroes.Count-1];
    }

    bool EnemyTurn(Unit e)
    {
        if(e.poison>0){e.poison--;Hit(e,5,0);if(e.hp==0)return false;}
        if(e.blocked && e.pattern==null){e.blocked=false;return true;}
        if(e.Role=="Shaman" && e.heals<2 && e.cd==0)
        {
            Unit weak=null;
            foreach(var other in enemies)
                if(other.Role!="Shaman" && other.Pct<=50 && (weak==null || other.Pct<weak.Pct)) weak=other;
            if(weak!=null){weak.Heal(Round(weak.s.hp*.25f));e.heals++;e.cd=2;return true;}
        }
        bool third=++e.attacks%3==0;
        if(e.cd>0)e.cd--;
        Unit t=Choose(e,third && e.Role=="Bandit");
        repeats=previous==t?repeats+1:1;previous=t;
        float mod=e.blocked ? .5f:1;e.blocked=false;
        if(defenseItems>0 && (e.pattern!=null || third || t.Pct<40))
        {defenseItems--;usedItems++;mod*=data.defense;}
        bool defended=Correct();
        int dmg=e.s.dmg,otherDamage=0;
        bool half=false,drain=false;
        if(e.pattern!=null)
        {
            var hit=e.pattern.Strike(dmg,t.id,t.Pct,defended,heroes.Count);
            dmg=hit.Primary;otherDamage=hit.Others;half=hit.HalfArmor;drain=hit.Drain;
        }
        else
        {
            half=e.Role=="Sorcerer" || third && e.Role=="Brute";
            float scale=e.Role switch {
                "Bandit"=>third?1.5f:t.Pct<40?1.25f:1,
                "Brute" when third=>1.6f,
                "Berserker"=>e.Pct<=25?(e.stand?1.35f:1.75f):e.Pct<=50?1.2f:e.Pct<=75?1.1f:1,
                "Sorcerer" when third=>heroes.Count==1?1.25f:heroes.Count==2 ? .8f:.6f,
                "Trickster" when third=>1.25f,
                _=>1
            };
            if(e.Role=="Berserker" && e.Pct<=25)e.stand=true;
            if(third && e.Role=="Trickster" && !defended)mana=Math.Max(0,mana-10);
            if(third && e.Role=="Sorcerer")otherDamage=dmg;
            mod*=scale;
        }
        void Apply(Unit h,int amount)
        {
            int dealt=Round(amount*mod);
            if(defended)dealt=Round(dealt*h.s.taken/100f);
            int before=h.hp;
            Hurt(h,dealt,half);
            if(drain)e.Heal(Mathf.CeilToInt((before-h.hp)*.5f));
            if(defended && h.Role=="Undead")h.Heal(5);
        }
        if(otherDamage>0)for(int i=heroes.Count-1;i>=0;i--)
            if(heroes[i]!=t)Apply(heroes[i],otherDamage);
        Apply(t,dmg);
        if(defended)
        {
            mana=Math.Min(cap,mana+t.s.regen);
            if(t.s.power>0)Hit(e,Round(t.s.dmg*t.s.power/100f),t.id);
        }
        if(t==tank && --taunt==0)tank=null;
        return e.hp>0;
    }

    Unit Draw(List<Unit> side)
    {
        int n=0;
        foreach(var u in side)if(!u.used)n++;
        if(n==0){foreach(var u in side)u.used=false;n=side.Count;}
        int j=rng.Next(n);
        foreach(var u in side)if(!u.used && j--==0)return u;
        throw new Exception("Empty turn bag");
    }

    int Attempt(Spec[][] level, int[] reached, int[] entryHp)
    {
        heroes.Clear();enemies.Clear();
        for(int i=0;i<3;i++)heroes.Add(new Unit(party[i],i+1));
        mana=cap=knowledge?120:100;
        pacts=0;attackItems=defenseItems=items?1:0;
        for(int w=0;w<level.Length;w++)
        {
            reached[w]++;
            entryHp[w]+=Round(100f*heroes.Sum(h=>h.hp)/party.Sum(s=>s.hp));
            previous=tank=null;taunt=repeats=0;
            foreach(var h in heroes)
            {
                h.s=h.original;h.used=h.cast=h.shift=false;h.threat=1;h.shield=h.buff=0;
            }
            int limit=level[w].Length;
            if(smaller && w==3 && limit==4)limit--;
            for(int i=0;i<limit;i++)enemies.Add(new Unit(level[w][i],i+1));
            int last=-1,streak=0,steps=0;
            while(enemies.Count>0 && heroes.Count>0)
            {
                if(++steps>1000)throw new Exception("Stalled wave");
                int side=streak>=2?1-last:rng.Next(2);
                var a=Draw(side==0?heroes:enemies);
                if(side==0)HeroTurn(a);
                else if(!EnemyTurn(a))continue;
                if(a.hp==0)continue;
                a.used=true;
                streak=side==last?streak+1:1;last=side;
            }
            if(heroes.Count==0)return 0;
        }
        return 1;
    }

    string Row(int level,string mode,int trials)
    {
        var waves=data.levels[level];
        var reaches=new int[waves.Length];var hp=new int[waves.Length];
        int wins=0;
        for(int i=0;i<trials;i++)wins+=Attempt(waves,reaches,hp);
        int end=waves.Length-1;
        string rates=string.Join(",",Enumerable.Range(0,5).Select(w=>w<waves.Length?reaches[w].ToString():""));
        string team=string.Join(" ",party.Select(s=>s.role));
        return FormattableString.Invariant($"{level+1},{team},{mode},{accuracy},{trials},{wins},{waves.Length},{rates},{hp[end]},{turns},{casts},{spent},{usedItems}");
    }

    static Task<string> running;
    public static string Status()=>running==null?"Idle":running.IsFaulted?running.Exception.ToString():running.IsCompleted?running.Result:"Running";
    [MenuItem("Tools/Quiz Quest/Simulate main levels")]
    public static void Run()=>Start(false);
    [MenuItem("Tools/Quiz Quest/Test late wave changes")]
    public static void Variants()=>Start(true);
    static void Start(bool variants)
    {
        if(running!=null && !running.IsCompleted)return;
        var data=new Dataset();
        string file=Path.GetFullPath(variants?"Temp/SmallerWaves.csv":"Temp/Campaign.csv");
        running=Task.Run(()=>
        {
            var jobs=new List<(int level,int team,int acc,string mode)>();
            for(int n=0;n<50;n++)
                for(int t=0;t<data.teams.Count;t++)
                    foreach(int rate in new[]{50,70,85,100})
                    {
                        if(variants)
                        {
                            if(t>=7 && n%5==4 && (rate==70 || rate==85))
                            {
                                jobs.Add((n,t,rate,"Smaller"));
                            }
                            continue;
                        }
                        jobs.Add((n,t,rate,"Standard"));
                        if(rate!=70)continue;
                        jobs.Add((n,t,rate,"NoItems"));
                        jobs.Add((n,t,rate,"Normals"));
                        if(t>=7)jobs.Add((n,t,rate,"Mixed"));
                    }
            var rows=new string[jobs.Count+1];
            rows[0]="Level,Team,Mode,Accuracy,Trials,Wins,Waves,Reach1,Reach2,Reach3,Reach4,Reach5,FinalWaveEntryHpPctSum,HeroTurns,Casts,ManaSpent,ItemsUsed";
            Parallel.For(0,jobs.Count,new ParallelOptions{MaxDegreeOfParallelism=4},i=>
            {
                var j=jobs[i];
                var sim=new CampaignBalance(data,data.teams[j.team],j.acc,j.mode,500000*j.level+1000*j.team+j.acc);
                rows[i+1]=sim.Row(j.level,j.mode,200);
            });
            File.WriteAllLines(file,rows);
            return $"{jobs.Count*200} attempts saved to {file}";
        });
        running.ContinueWith(task=>Debug.Log(Status()),TaskScheduler.FromCurrentSynchronizationContext());
    }
}
