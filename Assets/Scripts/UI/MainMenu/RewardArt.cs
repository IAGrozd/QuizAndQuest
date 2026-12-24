using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Draw at UI resolution so small badges and the large chest share the same facets.
public class RewardArt : MaskableGraphic
{
    public enum Shape { Crystal, Lock, Chest, Rays, Star, BrokenShield }
    public Shape shape;
    public bool open;
    VertexHelper mesh;
    Rect bounds;
    public static Color32 Tint(int c, byte a=255) => new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,a);
    void Point(float x,float y,int c,byte a=255) =>
        mesh.AddVert(new Vector3(bounds.x+x*bounds.width/100,bounds.y+y*bounds.height/100),Tint(c,a)*color,Vector2.zero);
    void Tri(int c,float x,float y,float u,float v,float s,float t)
    {
        int i=mesh.currentVertCount;
        Point(x,y,c); Point(u,v,c); Point(s,t,c);
        mesh.AddTriangle(i,i+1,i+2);
    }
    void Box(int c,float x,float y,float w,float h)
    {
        Tri(c,x,y,x,y+h,x+w,y+h);
        Tri(c,x,y,x+w,y+h,x+w,y);
    }
    void Gem()
    {
        Tri(0x630e37,0,61,100,61,50,0);
        Tri(0x920d40,4,62,50,6,96,62);
        Tri(0xff285e,4,62,29,62,50,6);
        Tri(0xe20949,29,62,70,62,50,6);
        Tri(0xff6195,29,62,50,6,46,62);
        Tri(0xff98a8,4,62,25,91,29,62);
        Tri(0xff4076,25,91,29,62,50,91);
        Tri(0xffbccc,29,62,50,91,70,62);
        Tri(0xff1751,50,91,70,62,76,91);
        Tri(0xbf114d,70,62,76,91,96,62);
        Box(0xffecdf,10,61,65,3);
        Tri(0xffffff,16,68,27,86,33,86);
    }
    void Padlock()
    {
        for(int i=0;i<16;i++)
        {
            float a=i*Mathf.PI/16,b=a+Mathf.PI/16;
            Vector2 p=new Vector2(Mathf.Cos(a),Mathf.Sin(a)), q=new Vector2(Mathf.Cos(b),Mathf.Sin(b));
            Tri(0xffeda4,50+p.x*30,62+p.y*30,50+q.x*30,62+q.y*30,50+p.x*16,62+p.y*16);
            Tri(0xffeda4,50+p.x*16,62+p.y*16,50+q.x*30,62+q.y*30,50+q.x*16,62+q.y*16);
        }
        Box(0xffeda4,20,45,14,18); Box(0xffeda4,66,45,14,18);
        Box(0x441d24,7,2,86,56); Box(0xc16a20,11,7,78,48);
        Box(0xffc448,11,14,78,41); Box(0xfff0a3,11,49,78,6);
        Box(0x40162a,41,31,18,12); Box(0x40162a,45,19,10,13);
    }
    void Treasure()
    {
        int y=open ? 68 : 46;
        Box(0x341a27,5,7,90,43);
        Box(0x351b29,4,y,92,25);
        Box(0x351b29,9,y+22,82,6);
        Box(0x963c1b,8,y+5,84,17);
        Box(0xe38430,10,y+17,80,7);
        Box(0xffc662,12,y+23,76,2);
        Box(0x602021,7,y+11,86,2);
        for(int k=0;k<3;k++)
        {
            Box(0x87331e,9,13+k*10,82,9);
            Box(0xc65a22,9,19+k*10,82,3);
        }
        if(open)
        {
            Box(0xffb01e,8,46,84,22); Box(0xfff9a4,10,46,80,15);
            Box(0xfffee4,12,46,76,9);
        }
        foreach(int x in new[]{10,78})
        {
            Box(0xaf5215,x,y+2,12,24); Box(0xffc438,x+2,y+2,8,24);
            Box(0xfff6af,x+2,y+19,8,7);
            Box(0x9c4616,x,10,12,34); Box(0xf19a23,x+2,10,8,34);
            Box(0xffde6a,x+2,10,2,34);
            foreach(int h in new[]{17,35,y+9}) Box(0x82311b,x+4,h,4,4);
        }
        foreach(int h in new[]{8,42,y})
        {
            Box(0xaf561b,4,h,92,6); Box(0xffbf32,4,h+2,92,4); Box(0xffefa0,5,h+5,90,1);
        }
        Box(0x572427,37,29,26,23); Box(0xffdb51,39,31,22,20);
        Tri(0x852444,40,44,60,44,50,32); Tri(0xff4982,40,44,60,44,50,50);
        Tri(0xf51754,46,44,54,44,50,32);
    }
    void BrokenShield()
    {
        // Each half has a bronze edge, a gold bevel and a faceted enamel face.
        for (int side = 0; side < 2; side++)
        {
            bool left = side == 0;
            var edge = left
                ? new Vector2[] { new(48,98), new(4,82), new(9,43), new(20,23),
                    new(40,8), new(53,45), new(34,43) }
                : new Vector2[] { new(60,91), new(46,51), new(65,54), new(49,2),
                    new(78,20), new(91,40), new(97,76) };
            Vector2 center = left ? new(26,60) : new(76,56);
            for (int j = 0; j < edge.Length; j++)
            {
                var a = edge[j];
                var b = edge[(j+1)%edge.Length];
                var u = Vector2.Lerp(a, center, .24f);
                var v = Vector2.Lerp(b, center, .24f);
                Tri(j == 0 || j == 6 ? 0xffe198 : 0xe59a42, a.x,a.y,b.x,b.y,u.x,u.y);
                Tri(0x9b4726, u.x,u.y,b.x,b.y,v.x,v.y);
                Tri(left ? (j < 2 ? 0xf34a32 : 0xa21522) : (j > 4 ? 0xcb2631 : 0x710f25),
                    center.x,center.y,u.x,u.y,v.x,v.y);
            }
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        mesh=vh; mesh.Clear(); bounds=rectTransform.rect;
        if(shape==Shape.Crystal) Gem();
        if(shape==Shape.Lock) Padlock();
        if(shape==Shape.Chest) Treasure();
        if(shape==Shape.BrokenShield) BrokenShield();
        if(shape==Shape.Star)
        {
            for(int i=0;i<10;i++)
            {
                float a=Mathf.PI*(.5f+i*.2f), b=a+Mathf.PI*.2f;
                float r=i%2==0?50:24, s=74-r;
                Tri(i%2==0?0xffe682:0xffa712,50,50,
                    50+s*Mathf.Cos(b),50+s*Mathf.Sin(b),50+r*Mathf.Cos(a),50+r*Mathf.Sin(a));
            }
        }
        if(shape==Shape.Rays)
            for(int i=0;i<96;i++)
            {
                int n=mesh.currentVertCount;
                Point(50,50,0xffe75b,(byte)(i%6<2?255:154));
                for(int j=i;j<=i+1;j++)
                {
                    float a=j*Mathf.PI/48;
                    Point(50+50*Mathf.Cos(a),50+50*Mathf.Sin(a),0xffad25,0);
                }
                mesh.AddTriangle(n,n+1,n+2);
            }
        mesh=null;
    }

    public static T Make<T>(Transform parent,string label,float x,float y,float w,float h) where T:Graphic
    {
        var r=(RectTransform)new GameObject(label,typeof(RectTransform),typeof(CanvasRenderer)).transform;
        r.SetParent(parent,false);
        r.sizeDelta=new Vector2(w,h); r.anchoredPosition=new Vector2(x,y);
        var g=r.gameObject.AddComponent<T>(); g.raycastTarget=false;
        return g;
    }
    public static RewardArt Art(Transform p,Shape kind,float x,float y,float size)
    {
        var g=Make<RewardArt>(p,kind.ToString(),x,y,size,size);
        g.shape=kind;
        return g;
    }
    public static TextMeshProUGUI Label(Transform p,string text,float x,float y,float w,float h,float size)
    {
        var t=Make<TextMeshProUGUI>(p,"Label",x,y,w,h);
        t.text=text; t.fontStyle=FontStyles.Bold; t.fontSize=size;
        t.alignment=TextAlignmentOptions.Center; t.color=Tint(0xffedb5);
        t.enableAutoSizing=true; t.fontSizeMin=size*.55f; t.fontSizeMax=size;
        return t;
    }
}
