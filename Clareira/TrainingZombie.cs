using UnityEngine;

namespace Clareira {
public sealed class TrainingZombie : MonoBehaviour {
    public int Health { get; private set; } = 64;
    public bool Alive => Health > 0;
    public Vector3 Center => transform.position+Vector3.up;
    SwordCombat trainer;
    CharacterController mover;
    Transform model;
    readonly Transform[] limbs=new Transform[4];
    readonly Quaternion[] rest=new Quaternion[4];
    LineRenderer ring;
    Renderer[] surfaces;
    MaterialPropertyBlock tint;
    float phase, nextAttack, windup, hitTime=-10, fallSpeed, deathTime;
    int number;
    Vector3 strikeDirection;
    static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
    public void Bind(SwordCombat owner,GameObject art,int index) {
        trainer=owner;number=index;tint=new MaterialPropertyBlock();
        mover=gameObject.AddComponent<CharacterController>();
        mover.height=1.72f;mover.center=Vector3.up*.88f;mover.radius=.26f;mover.stepOffset=.25f;
        model=Instantiate(art,transform,false).transform;
        string[] names={"BracoL","BracoR","PernaL","PernaR"};
        foreach(var bone in model.GetComponentsInChildren<Transform>()){
            int i=System.Array.IndexOf(names,bone.name);
            if(i>=0){limbs[i]=bone;rest[i]=bone.localRotation;}
        }
        surfaces=model.GetComponentsInChildren<Renderer>();
        var marker=new GameObject("Indicador");marker.transform.SetParent(transform,false);
        ring=marker.AddComponent<LineRenderer>();ring.useWorldSpace=false;ring.loop=true;
        ring.widthMultiplier=.036f;ring.positionCount=40;
        ring.sharedMaterial=surfaces[0].sharedMaterial;
        for(int i=0;i<40;i++){
            float a=2*Mathf.PI*i/40;
            ring.SetPosition(i,new Vector3(Mathf.Cos(a)*.43f,.06f,Mathf.Sin(a)*.43f));
        }
        ring.enabled=false;phase=index*1.7f;
    }
    public void RestoreHealth(int hp){Health=Mathf.Clamp(hp,1,64);}
    public void Hit(int amount) {
        if(!Alive)return;
        Health=Mathf.Max(0,Health-amount);
        hitTime=Time.time;windup=0;nextAttack=Time.time+.55f;
        if(!Alive){deathTime=Time.time;mover.enabled=false;ring.enabled=false;trainer.Survival?.EnemyFell(transform.position);}
    }
    void OnDisable(){windup=0;}
    void Update() {
        if(!model)return;
        if(!Alive) {
            var t=Mathf.Clamp01((Time.time-deathTime)/.42f);
            model.localRotation=Quaternion.Euler(-80*t,0,12*t);
            if(Time.time>deathTime+1.25f)gameObject.SetActive(false);
            return;
        }
        if(!trainer.CanFight){windup=0;return;}
        if(trainer.Survival && trainer.Survival.Repel(transform.position,out var retreat)){
            windup=0;ring.enabled=false;mover.Move((retreat*1.65f+Vector3.down*2)*Time.deltaTime);
            if(retreat.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(retreat);return;
        }
        Vector3 delta=trainer.transform.position-transform.position;
        delta.y=0;float distance=delta.magnitude;
        var direction=distance>.01f?delta/distance:transform.forward;
        bool clear=!Physics.Linecast(Center,trainer.transform.position+Vector3.up,Joinery.AimMask,QueryTriggerInteraction.Ignore);
        bool moving=distance>1.22f && windup==0 && Time.time-hitTime>.19f;
        if(windup==0)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(direction),235*Time.deltaTime);
        var velocity=Vector3.zero;
        if(moving) {
            Vector3 steer=direction;
            if(Physics.SphereCast(Center,.23f,direction,out var h,1.15f,Joinery.AimMask,QueryTriggerInteraction.Ignore)){
                var tangent=Vector3.Cross(Vector3.up,h.normal).normalized;
                if(Vector3.Dot(tangent,direction)<-.06f || (Mathf.Abs(Vector3.Dot(tangent,direction))<=.06f && number%2==0)) tangent=-tangent;
                steer=(direction*.18f+tangent).normalized;
            }
            velocity=steer*(1.05f+.1f*number);
        }
        fallSpeed=mover.isGrounded?-2:Mathf.Max(-16,fallSpeed-18*Time.deltaTime);
        mover.Move((velocity+Vector3.up*fallSpeed)*Time.deltaTime);
        if(windup>0 && Time.time>=windup){
            if(clear && distance<=1.68f && Mathf.Abs(trainer.transform.position.y-transform.position.y)<1.25f &&
                Vector3.Angle(direction,strikeDirection)<48)trainer.TakeHit(12);
            windup=0;nextAttack=Time.time+1.3f;
        } else if(windup==0 && clear && distance<1.48f && Time.time>=nextAttack){
            windup=Time.time+.65f;strikeDirection=direction;
        }
        phase+=Time.deltaTime*(moving?6:2);
        float step=Mathf.Sin(phase)*(moving?22:3);
        for(int i=0;i<4;i++)if(limbs[i]){
            float a=(i==0||i==3)?step:-step;
            if(i<2)a+=(windup>0?-63:-21);
            limbs[i].localRotation=rest[i]*Quaternion.Euler(a,0,0);
        }
        model.localPosition=Vector3.up*Mathf.Abs(Mathf.Cos(phase))*(moving?.025f:.005f);
        model.localRotation=Quaternion.Euler(Time.time-hitTime<.14f?-10:0,0,0);
        bool selected=trainer.Target==this;
        ring.enabled=selected || windup>0;
        if(ring.enabled){
            tint.Clear();tint.SetColor(BaseColor,windup>0?new Color(1,.19f,.05f):new Color(1,.75f,.18f));
            ring.SetPropertyBlock(tint);
        }
    }
}
}
