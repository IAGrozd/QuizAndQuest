using UnityEngine;

public sealed class ForestMotion : MonoBehaviour
{
    public enum Kind { Butterfly, Jaws, Helix, Cell, Vine, Glow, Lily }
    public Kind kind;
    public Transform left, right;
    public Light glow;
    public float speed = 1, phase;
    Vector3 origin;
    Quaternion initial, a, b;
    void Awake()
    {
        origin=transform.localPosition;
        initial=transform.localRotation;
        if(left) a=left.localRotation;
        if(right) b=right.localRotation;
    }
    void Update()
    {
        float t=Time.time*speed+phase;
        switch(kind)
        {
            case Kind.Butterfly:
                transform.localPosition=origin+new Vector3(1.7f*Mathf.Sin(t),.45f*Mathf.Sin(2.4f*t),.78f*Mathf.Cos(t));
                transform.localRotation=initial*Quaternion.Euler(0,-57.3f*t,0);
                float flap=16+42*Mathf.Sin(t*19);
                left.localRotation=a*Quaternion.AngleAxis(flap,Vector3.up);
                right.localRotation=b*Quaternion.AngleAxis(-flap,Vector3.up);
                break;
            case Kind.Jaws:
                float bite=23*Mathf.Pow(.5f+.5f*Mathf.Cos(t*1.6f),6);
                left.localRotation=a*Quaternion.AngleAxis(bite,Vector3.right);
                right.localRotation=b*Quaternion.AngleAxis(-bite,Vector3.right);
                break;
            case Kind.Helix: transform.localRotation=initial*Quaternion.Euler(0,t*24,0);break;
            case Kind.Cell:
                transform.localPosition=origin+Vector3.up*(.6f*Mathf.Sin(t));
                transform.localRotation=initial*Quaternion.Euler(12*t,20*t,0);break;
            case Kind.Vine: transform.localRotation=initial*Quaternion.Euler(0,0,4*Mathf.Sin(t));break;
            case Kind.Glow: glow.intensity=2.7f+1.6f*Mathf.Sin(t*1.8f);break;
            case Kind.Lily: transform.localPosition=origin+Vector3.up*(.038f*Mathf.Sin(t));break;
        }
    }
}
