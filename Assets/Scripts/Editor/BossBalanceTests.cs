using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;
using Style = BossCombat.Style;

// Reproducible basic-attack baseline. QTE keys always succeed. No consumables,
// active skills, prior buffs or stage simulation. The same accuracy applies to both quizzes.
public static class BossBalanceTests
{
    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    static void Mechanics()
    {
        BossPattern p = new BossPattern(Style.CursedLibrarian);
        BossPattern.Hit Hit(int power, bool defended = false, int id = 1, int count = 3)
            => p.Strike(power, id, 30, defended, count);
        Check(!Hit(20).Drain && !Hit(20).Drain && Hit(20).Drain, "Drain");
        p = new BossPattern(Style.ArenaKing);
        Check(p.Mitigate(25,true)==20 && !Hit(22).HalfArmor && !Hit(22).HalfArmor && Hit(22).HalfArmor,"Armor");
        p = new BossPattern(Style.CursedCaptain);
        Check(Hit(23).Primary==35 && Hit(23).Primary==26 && Hit(23).Primary==26 && Hit(23).Primary==35,"Cooldown");
        p = new BossPattern(Style.ImmortalEmperor);
        Check(p.Mitigate(20,true)==17 && Hit(24).Primary==24,"Authority");
        p.Damaged(145,290,1,145);
        Check(p.Mitigate(20,true)==20 && Hit(24).Primary==30 && Hit(24).Primary==42,"Emperor");
        p = new BossPattern(Style.MadPainter);
        Check(Hit(25).Primary==25 && Hit(25).Primary==35 && Hit(25).Others==15,"Painter");
        Hit(25); Hit(25);
        Check(Hit(25,count:1).Primary==31,"Solo paint");
        p = new BossPattern(Style.MutationKing);
        Check(p.Damaged(140,280,1,140)==98 && p.Damaged(130,280,2,108)==0 && Hit(25).Primary==30,"Mutation");
        p = new BossPattern(Style.NumberLord);
        Check(Hit(26).Primary==20 && Hit(26).Primary==26 && Hit(26).Primary==46,"Sequence");
        p = new BossPattern(Style.RiddleMaster);
        Hit(27); Hit(27); Hit(27);
        Check(Hit(27,true).Primary==35 && p.Stacks==0 && Hit(27).Primary==14,"Curse");
        Check(p.Mitigate(5,false)==5 && p.Mitigate(20,true)==24 && p.Mitigate(20,true)==20,"Exposure");
        p = new BossPattern(Style.MadAlchemist);
        Check(Hit(28).Primary==28 && Hit(28).Primary==32 && Hit(28).Primary==36 && Hit(28).Others==10 && p.Stacks==0,"Acid");
        Hit(28); Check(Hit(28,id:2).Primary==28 && Hit(28,true,2).Others==0 && p.Stacks==0,"Cleanse");
        p = new BossPattern(Style.GravityLord);
        Check(Hit(30).Others==0 && Hit(30).Others==0 && Hit(30).Others==10,"Wave");
        p.Damaged(290,440,1,150);
        Check(Hit(30).Primary==33 && Hit(30).Others==12,"Collapse");
        p.Damaged(145,440,1,145);
        foreach (var n in new[]{3,2,1})
            Check(Hit(30).Primary==36 && Hit(30).Others==0 && Hit(30,count:n).Primary==(n==1?43:n==2?28:22),"Hole");
        p = new BossPattern(Style.CursedLibrarian);
        float Weight(int id,string role) => p.Weight(id,role,100,false,false,false);
        Check(Mathf.Approximately(Weight(1,"Tank"),1.6f) && Mathf.Approximately(Weight(2,"Mage"),1.36f),"Preference");
        foreach(float factor in new[]{.6f,.25f,.1f}) { Hit(20); Check(Mathf.Approximately(Weight(1,"Tank"),1.6f*factor),"Repeats"); }
    }

    class Stats
    {
        public readonly string role;
        public readonly int hp, damage, dodge, counter, power, taken;
        public Stats(XElement x)
        {
            role = (string)x.Element("Class");
            var s = x.Element("Stats");
            var d = x.Element("Defense") ?? s;
            hp = (int)s.Attribute("MaxHp");
            damage = (int)s.Attribute("AttackDamage");
            dodge = (int?)s.Attribute("DodgeChancePercent") ?? 0;
            counter = (int?)s.Attribute("CounterChancePercent") ?? 0;
            power = (int)d.Attribute("CounterDamagePercent");
            taken = (int?)d.Attribute("DamageTakenPercent") ?? 100;
        }
    }

    static int Fight(Style style, Stats boss, Stats[] team, int accuracy, int start, System.Random rng)
    {
        var p = new BossPattern(style);
        int hp = boss.hp, poison = 0, turns = 0, previous = -1, streak = 0;
        int[] life = team.Select(a=>Mathf.RoundToInt(a.hp*start/100f)).ToArray();
        var bag = new List<int>();
        var live = new List<int>{0,1,2};
        float Percent(int i) => life[i]*100f/team[i].hp;
        void Damage(int amount, int id)
        {
            int dealt = Math.Min(hp,p.Mitigate(amount,id!=0));
            hp -= dealt;
            hp += p.Damaged(hp,boss.hp,id,dealt);
        }
        int Hurt(int i,int amount,bool halfArmor=false)
        {
            if (team[i].role=="Tank") amount = Mathf.RoundToInt(amount*(1f - BattleCombatStats.TankArmor * (halfArmor ? .5f : 1f)));
            int dealt = Math.Min(life[i],amount);
            life[i] -= dealt;
            return dealt;
        }
        while (hp>0 && live.Count>0)
        {
            int side = streak==2 ? 1-previous : rng.Next(2);
            streak = side==previous ? streak+1 : 1;
            previous = side;
            if (side==0)
            {
                if (++turns>500) throw new Exception("Stalled encounter");
                if (bag.Count==0) bag.AddRange(live);
                int index = rng.Next(bag.Count), i = bag[index];
                bag.RemoveAt(index);
                if (rng.Next(100)>=accuracy) continue;
                var a = team[i];
                int damage = a.damage;
                if (a.role=="Assassin" && rng.Next(100)<20) damage = Mathf.CeilToInt(damage*1.5f);
                if (a.role=="Undead") poison=3;
                if (a.role=="Healer")
                {
                    int w = live.OrderBy(Percent).First();
                    life[w] = Math.Min(team[w].hp,life[w]+5);
                }
                bool dodge = rng.Next(100)<boss.dodge;
                Damage(dodge ? Mathf.RoundToInt(damage*.5f) : damage,i+1);
                if (!dodge && hp>0 && rng.Next(100)<boss.counter)
                    Hurt(i,Mathf.RoundToInt(boss.damage*boss.power/100f));
            }
            else
            {
                if (poison>0) { poison--; Damage(5,0); if (hp==0) break; }
                int maxHp = live.Max(i=>life[i]), maxPower = live.Max(i=>team[i].damage);
                int maxContribution = live.Max(i=>p.Contribution(i+1));
                float Weight(int i) => p.Weight(i+1,team[i].role,Percent(i),team[i].damage==maxPower,
                    life[i]==maxHp,maxContribution>0 && p.Contribution(i+1)==maxContribution);
                double roll = rng.NextDouble()*live.Sum(Weight);
                int target = live[live.Count-1];
                foreach(int i in live) if ((roll-=Weight(i))<0) { target=i; break; }
                bool defended = rng.Next(100)<accuracy;
                var hit = p.Strike(boss.damage,target+1,Percent(target),defended,live.Count);
                foreach(int i in live)
                {
                    int amount = i==target ? hit.Primary : hit.Others;
                    if (amount==0) continue;
                    if (defended) amount = Mathf.RoundToInt(amount*team[i].taken/100f);
                    int dealt = Hurt(i,amount,hit.HalfArmor);
                    if (defended && life[i]>0 && team[i].role=="Undead") life[i]=Math.Min(team[i].hp,life[i]+5);
                    if (hit.Drain) hp=Math.Min(boss.hp,hp+Mathf.CeilToInt(dealt*.5f));
                }
                if (defended && team[target].power>0)
                    Damage(Mathf.RoundToInt(team[target].damage*team[target].power/100f),target+1);
            }
            live.RemoveAll(i=>life[i]<=0);
            bag.RemoveAll(i=>life[i]<=0);
        }
        return hp==0 ? turns : -1;
    }

    [MenuItem("Tools/Quiz Quest/Test boss balance")]
    public static void Run() => Debug.Log(Simulate());

    public static string Simulate()
    {
        Mechanics();
        var heroes = XDocument.Load("Assets/Data/XML/Resources/Heroes/XML/Heroes.xml").Root.Elements("Hero")
            .Select(x=>new Stats(x)).GroupBy(s=>s.role).ToDictionary(g=>g.Key,g=>g.First());
        var bosses = Directory.GetFiles("Assets/Data/XML/Resources/Enemies/XML","*.xml")
            .SelectMany(file=>XDocument.Load(file).Root.Elements("Enemy"))
            .Where(x=>((string)x.Attribute("Id")).StartsWith("Boss_"))
            .ToDictionary(x=>(Style)Enum.Parse(typeof(Style),((string)x.Attribute("Id")).Substring(5)));
        var csv = new StringBuilder("Boss,Team,StartHP,Accuracy,Fights,Wins,WinPercent,MeanWinningHeroTurns\n");
        var rng = new System.Random(509);
        const int trials = 500;
        foreach (Style style in Enum.GetValues(typeof(Style)))
        {
            var xml = bosses[style];
            var boss = new Stats(xml);
            Check(!(bool)xml.Element("EnragedPhase").Attribute("Enabled"),style+" legacy enrage");
            string file = style==Style.ArenaKing ? "KingWorrier" : "Boss_"+style;
            string path = Directory.GetFiles("Assets/Prefabs/Bosses",file+".prefab",SearchOption.AllDirectories).Single();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<BossCombat>();
            Check(prefab.style==style && prefab.health==boss.hp && prefab.damage==boss.damage,style+" prefab");
            foreach(string roles in new[]{"Hero Tank Assassin","Tank Healer Undead","Mage Assassin Druid"})
            foreach(int start in new[]{100,70})
            foreach(int accuracy in new[]{50,70,85,100})
            {
                var team = roles.Split(' ').Select(key=>heroes[key]).ToArray();
                int wins=0, turns=0;
                for(int trial=0;trial<trials;trial++)
                {
                    int result = Fight(style,boss,team,accuracy,start,rng);
                    if (result>=0) { wins++; turns+=result; }
                }
                csv.AppendLine(FormattableString.Invariant($"{style},{roles},{start},{accuracy},{trials},{wins},{100.0*wins/trials:F1},{(wins==0?double.NaN:(double)turns/wins):F1}"));
            }
        }
        File.WriteAllText("Temp/BossBalance.csv",csv.ToString());
        return "Mechanics and prefabs passed. See Temp/BossBalance.csv";
    }
}
