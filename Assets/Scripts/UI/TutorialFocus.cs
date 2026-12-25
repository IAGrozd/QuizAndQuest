using UnityEngine;
using UnityEngine.UI;

// One untextured mesh for all halos, frames and the moving pointer.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class TutorialFocus : MaskableGraphic
{
    readonly Vector3[] corners = new Vector3[4];
    readonly Rect[] frames = new Rect[10];
    int count;
    Rect group;
    float pulse;
    public System.Action<TutorialFocus> collect;
    public System.Action<Rect> avoidCard;

    void LateUpdate()
    {
        int previous = count;
        count = 0;
        if (!BattlePause.BlockInput) collect?.Invoke(this);
        if (count > 0) avoidCard?.Invoke(group);
        if (count + previous > 0) SetVerticesDirty();
    }

    Vector2 Local(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, null, out var p);
        return p;
    }

    public bool Mark(Component control)
    {
        if (!control || !control.gameObject.activeInHierarchy ||
            !(control.transform is RectTransform target)) return false;
        if (control is Selectable s && !s.IsInteractable()) return false;
        var root = target.GetComponentInParent<Canvas>()?.rootCanvas;
        if (!root || !root.isActiveAndEnabled) return false;
        Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        target.GetWorldCorners(corners);
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (var corner in corners)
        {
            var p = Local(RectTransformUtility.WorldToScreenPoint(cam, corner));
            min = Vector2.Min(min,p);
            max = Vector2.Max(max,p);
        }
        return Add(min,max);
    }

    public bool MarkUnit(Collider hitbox, Camera cam)
    {
        if (!hitbox || !hitbox.enabled || !cam) return false;
        Bounds b = hitbox.bounds;
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i=0; i<8; i++)
        {
            var world = new Vector3((i&1)==0 ? b.min.x : b.max.x,
                (i&2)==0 ? b.min.y : b.max.y, (i&4)==0 ? b.min.z : b.max.z);
            var p = cam.WorldToScreenPoint(world);
            if (p.z <= 0) return false;
            min = Vector2.Min(min,Local(p));
            max = Vector2.Max(max,Local(p));
        }
        return Add(min,max);
    }

    bool Add(Vector2 min, Vector2 max)
    {
        if (count == frames.Length || !rectTransform.rect.Contains((min+max)*.5f)
            || max.x-min.x < 2 || max.y-min.y < 2) return false;
        // Projected hitboxes can extend past a narrow viewport. Reserve the
        // maximum outer gold stroke and keep the pointer on the visible part.
        Rect view = rectTransform.rect;
        const float inset = 5f;
        var r = Rect.MinMaxRect(Mathf.Max(view.xMin+inset,min.x-6),
            Mathf.Max(view.yMin+inset,min.y-6),Mathf.Min(view.xMax-inset,max.x+6),
            Mathf.Min(view.yMax-inset,max.y+6));
        if (r.width < 8 || r.height < 8) return false;
        group = count == 0 ? r : Rect.MinMaxRect(Mathf.Min(group.xMin,r.xMin),
            Mathf.Min(group.yMin,r.yMin),Mathf.Max(group.xMax,r.xMax),Mathf.Max(group.yMax,r.yMax));
        frames[count++] = r;
        return true;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (count == 0) return;
        pulse = .5f + .5f*Mathf.Sin(Time.unscaledTime*5);
        for (int i=0; i<count; i++)
        {
            Ring(mesh,frames[i],-2,14+5*pulse,new Color(1,.48f,.04f,.6f),Color.clear);
            Ring(mesh,frames[i],-3,1,new Color(.28f,.12f,.03f),new Color(.6f,.28f,.06f));
            var gold = Color.Lerp(new Color(1,.66f,.12f),new Color(1,.97f,.65f),pulse);
            Ring(mesh,frames[i],0,3+pulse,gold,gold);
        }
        Rect view = rectTransform.rect;
        Vector2 dir = Vector2.up;
        float distance = group.height*.5f;
        // Central dialogs put their instructions directly above the controls.
        if (Mathf.Abs(group.center.x-view.center.x) < view.width*.12f &&
            group.xMin-view.xMin > 100 && group.yMin > view.yMin+100)
        {
            dir = Vector2.left;
            distance = group.width*.5f;
        }
        else if (view.yMax-group.yMax < 100)
        {
            dir = Vector2.down;
            if (group.yMin-view.yMin < 100)
            {
                dir = group.center.x > view.center.x ? Vector2.left : Vector2.right;
                distance = group.width*.5f;
            }
        }
        Vector2 tip = group.center + dir*(distance+10+12*pulse);
        Arrow(mesh,tip-dir*4,dir,1.22f,new Color(.19f,.09f,.04f,.95f));
        Arrow(mesh,tip,dir,1,new Color(1,.79f,.18f));
        Arrow(mesh,tip+dir*6,dir,.64f,new Color(1,.98f,.77f));
    }

    static void Ring(VertexHelper v, Rect r,float inner,float outer,Color a,Color b)
    {
        float radius = Mathf.Min(12,Mathf.Min(r.width,r.height)*.45f);
        int start = v.currentVertCount;
        for (int i=0;i<24;i++)
        {
            int quadrant = i/6;
            float angle = (quadrant + (i%6)/5f)*Mathf.PI*.5f;
            Vector2 n = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            var center = new Vector2(quadrant==0 || quadrant==3 ? r.xMax-radius : r.xMin+radius,
                quadrant<2 ? r.yMax-radius : r.yMin+radius);
            v.AddVert(center+n*(radius+inner),a,Vector2.zero);
            v.AddVert(center+n*(radius+outer),b,Vector2.zero);
        }
        for (int i=0;i<24;i++)
        {
            int j=start+i*2, k=start+((i+1)%24)*2;
            v.AddTriangle(j,k,j+1);
            v.AddTriangle(j+1,k,k+1);
        }
    }

    static void Arrow(VertexHelper v,Vector2 tip,Vector2 dir,float size,Color tint)
    {
        int i=v.currentVertCount;
        Vector2 side = new Vector2(-dir.y,dir.x)*size;
        dir *= size;
        v.AddVert(tip,tint,Vector2.zero);
        v.AddVert(tip+dir*32+side*24,tint,Vector2.zero);
        v.AddVert(tip+dir*32-side*24,tint,Vector2.zero);
        v.AddVert(tip+dir*26+side*9,tint,Vector2.zero);
        v.AddVert(tip+dir*26-side*9,tint,Vector2.zero);
        v.AddVert(tip+dir*54+side*9,tint,Vector2.zero);
        v.AddVert(tip+dir*54-side*9,tint,Vector2.zero);
        v.AddTriangle(i,i+1,i+2);
        v.AddTriangle(i+3,i+5,i+4);
        v.AddTriangle(i+4,i+5,i+6);
    }
}
