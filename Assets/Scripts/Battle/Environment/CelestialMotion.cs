using UnityEngine;

public class CelestialMotion : MonoBehaviour
{
    public enum Mode { Rotate, Swing, CradleLeft, CradleRight, Spring, Engine, Arc }
    public Mode mode;
    public Vector3 axis = Vector3.up;
    public float speed = 30, amplitude = 28, phase;
    public Transform load, rod;
    public LineRenderer arc;
    Quaternion initial;
    Vector3 scale, rest, pin, slider;
    float time;

    void Awake()
    {
        initial = transform.localRotation;
        scale = transform.localScale;
        if (load) rest = load.localPosition;
        if (rod) {
            pin = rod.localPosition-transform.localPosition;
            slider = rest-rod.localPosition;
        }
    }

    void Update()
    {
        time += Time.deltaTime;
        float angle = time*speed+phase;
        float wave = Mathf.Sin(angle*Mathf.Deg2Rad);
        switch (mode)
        {
            case Mode.CradleLeft: angle = amplitude*Mathf.Max(0,wave); break;
            case Mode.CradleRight: angle = amplitude*Mathf.Min(0,wave); break;
            case Mode.Swing: angle = amplitude*wave; break;
            case Mode.Spring:
                float stretch = amplitude*wave;
                transform.localScale = new Vector3(scale.x,scale.y,scale.z*(1+stretch));
                load.localPosition = rest+Vector3.forward*((rest.z-transform.localPosition.z)*stretch);
                return;
            case Mode.Engine:
                // The imported wheel turns in its local XZ plane.
                var offset = Quaternion.AngleAxis(angle,axis)*new Vector3(pin.x,0,pin.z);
                rod.localPosition = transform.localPosition+offset+Vector3.up*pin.y;
                float z = rest.z-rod.localPosition.z;
                float x = Mathf.Sign(slider.x)*Mathf.Sqrt(Mathf.Max(0,slider.sqrMagnitude-z*z));
                load.localPosition = new Vector3(rod.localPosition.x+x,rest.y,rest.z);
                rod.localRotation = Quaternion.FromToRotation(slider,new Vector3(x,0,z))*initial;
                break;
            case Mode.Arc:
                arc.enabled = wave > -.48f;
                if (!arc.enabled) return;
                int last = arc.positionCount-1;
                for (int i=1;i<last;i++) {
                    var p = Vector3.Lerp(arc.GetPosition(0),arc.GetPosition(last),(float)i/last);
                    p.y += amplitude*(Mathf.PerlinNoise(i*2.7f,Mathf.Floor(time*16)+phase)-.5f);
                    arc.SetPosition(i,p);
                }
                return;
        }
        transform.localRotation = initial*Quaternion.AngleAxis(angle,axis);
    }
}
