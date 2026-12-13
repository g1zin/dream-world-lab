using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clareira {
public sealed class SwordCombat : MonoBehaviour {
    public bool Equipped { get; private set; }
    public bool TargetMode { get; private set; } = true;
    public int Health { get; private set; } = 100;
    public TrainingZombie Target { get; private set; }
    public IReadOnlyList<TrainingZombie> Zombies => zombies;
    readonly List<TrainingZombie> zombies = new();
    Woodsman hero;
    Transform sword, upperArm;
    GameObject zombieModel;
    Quaternion grip;
    CharacterController motor;
    Vector3 evadeDirection;
    float evadeUntil, evadeReady;
    TrainingZombie lastHit;
    Vector3 swingDirection;
    TrainingZombie committedTarget;
    float began, recovery, sweepReady, eventUntil, defeatUntil;
    bool attacking, wide, resolved;
    string notice = "";

    public void Bind(Woodsman owner) {
        hero = owner;
        motor=owner.GetComponent<CharacterController>();
        grip = hero.hand.localRotation;
        if(hero.animator && hero.animator.isHuman)upperArm=hero.animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var model = Resources.Load<GameObject>("Combate/EspadaDaClareira");
        zombieModel = Resources.Load<GameObject>("Combate/ZumbiDaClareira");
        sword = Instantiate(model, hero.hand, false).transform;
        sword.gameObject.SetActive(false);
    }
    public void SetHealth(int value){Health=Mathf.Clamp(value,0,100);}
    public void RebindGrip(){grip=hero.hand.localRotation;upperArm=hero.animator.isHuman?hero.animator.GetBoneTransform(HumanBodyBones.RightUpperArm):null;}
    public void ClearNight(){foreach(var z in zombies)if(z){z.gameObject.SetActive(false);Destroy(z.gameObject);}zombies.Clear();Target=null;lastHit=null;CancelSwing();}
    public TrainingZombie NightEnemy(Vector3 where,int hp){
        var obj=new GameObject("Errante");obj.layer=2;obj.transform.position=where;
        var actor=obj.AddComponent<TrainingZombie>();actor.Bind(this,zombieModel,zombies.Count);actor.RestoreHealth(hp);zombies.Add(actor);return actor;
    }
    public FirstNight Survival=>hero?hero.Survival:null;
    public void SetEquipped(bool value) {
        if (Equipped == value) return;
        Equipped = value;
        evadeUntil=0;
        sword.gameObject.SetActive(value);
        CancelSwing();
        if(Survival)return;
        foreach (var z in zombies) if (z) z.gameObject.SetActive(value);
        if (value && zombies.Count == 0) Restart();
    }
    void CancelSwing() {
        attacking = false;
        hero.hand.localRotation = grip;
    }
    public void Restart() {
        foreach (var z in zombies) if (z) { z.gameObject.SetActive(false); Destroy(z.gameObject); }
        zombies.Clear();
        Target = null;
        CancelSwing();
        Health = 100; defeatUntil = sweepReady = recovery = evadeUntil = evadeReady = 0;lastHit=null;
        var origin = transform.position;
        var forward = hero.body.forward;
        for (int i = 0; i < 3; i++) {
            bool placed = false;
            for (int attempt = 0; attempt < 36 && !placed; attempt++) {
                float angle = -38 + i*33 + attempt*47;
                float radius = 5.4f + i*.7f + attempt%3;
                var sample = origin + Quaternion.Euler(0,angle,0)*forward*radius;
                if (!Physics.Raycast(sample+Vector3.up*6,Vector3.down,out var ground,16,1<<Joinery.TerrainLayer)) continue;
                var foot = ground.point + Vector3.up*.035f;
                if (Physics.CheckCapsule(foot+Vector3.up*.32f,foot+Vector3.up*1.45f,.29f,Joinery.AimMask,QueryTriggerInteraction.Ignore)) continue;
                if (zombies.Exists(z => (z.transform.position-foot).sqrMagnitude < 2.25f)) continue;
                var obj = new GameObject("Zumbi "+(i+1));
                obj.layer = 2; // Training actors do not intercept the carpenter's aiming ray.
                obj.transform.SetPositionAndRotation(foot,Quaternion.LookRotation(Vector3.ProjectOnPlane(origin-foot,Vector3.up)));
                var actor = obj.AddComponent<TrainingZombie>();
                actor.Bind(this,zombieModel,i);
                zombies.Add(actor); placed = true;
            }
        }
        Say(zombies.Count == 0 ? "Sem espaço. Vá para uma clareira e pressione T." : "Treino iniciado");
    }
    public void ToggleMode() {
        TargetMode = !TargetMode; Target = null; CancelSwing();
        Say(TargetMode ? "Alvo fixo · Tab para selecionar" : "Ação · a direção do golpe segue a câmera");
    }
    bool Visible(TrainingZombie z) {
        return z && z.Alive && !Physics.Linecast(hero.Eyes,z.Center,Joinery.AimMask,QueryTriggerInteraction.Ignore);
    }
    public void CycleTarget() {
        if (!TargetMode) return;
        int start = zombies.IndexOf(Target);
        for (int i=1;i<=zombies.Count;i++) {
            var z = zombies[(start+i)%zombies.Count];
            if (!Visible(z) || (z.Center-hero.Eyes).sqrMagnitude > 18*18) continue;
            var screen = hero.view.WorldToViewportPoint(z.Center);
            if (screen.z <= 0 || screen.x < 0 || screen.x > 1 || screen.y < 0 || screen.y > 1) continue;
            Target = z;
            Say(z.name);
            return;
        }
        Target=null; Say("Nenhum alvo visível");
    }
    static Vector3 Flat(Vector3 v) { v.y=0; return v; }
    bool Reach(TrainingZombie z, float radius) {
        return Visible(z) && Mathf.Abs(transform.position.y-z.transform.position.y)<1.3f &&
            Flat(z.transform.position-transform.position).sqrMagnitude <= radius*radius;
    }
    public bool BeginAttack(bool sweep) {
        if (!Equipped || Health==0 || Time.time<evadeUntil || attacking || Time.time<recovery || (sweep && Time.time<sweepReady)) return false;
        float range=sweep?2.25f:2.05f;
        if (TargetMode && !Reach(Target,range)) {
            Say(Target && Target.Alive ? "Alvo distante ou encoberto" : "Tab · selecione um zumbi");
            return false;
        }
        swingDirection=Flat(TargetMode ? Target.transform.position-transform.position : hero.view.transform.forward).normalized;
        if(swingDirection.sqrMagnitude<.01f)swingDirection=hero.body.forward;
        committedTarget=Target;
        attacking=true; wide=sweep; resolved=false; began=Time.time;
        if(Survival && !wide)Survival.Gesture("Corte");
        recovery=began+(sweep ? .75f:.41f);
        if(sweep)sweepReady=began+2.6f;
        return true;
    }
    void Resolve() {
        int hits=0;
        foreach(var z in zombies) {
            if (!Reach(z,wide?2.25f:2.05f)) continue;
            var offset=Flat(z.transform.position-transform.position);
            if (TargetMode && !wide && z!=committedTarget) continue;
            if (Vector3.Angle(swingDirection,offset)>(wide?72f:24f)) continue;
            z.Hit(wide?26:18);lastHit=z;
            hits++;
        }
        Say(hits==0?"Golpe no vazio":(wide?"Varredura":"Corte")+" · "+hits+" acerto"+(hits==1?"":"s"));
        if(Target && !Target.Alive)Target=null;
    }
    public void TakeHit(int damage) {
        if((!Equipped && !Survival) || Health<=0 || Time.time<evadeUntil)return;
        Health=Mathf.Max(0,Health-damage);
        if(Health==0) { defeatUntil=Time.time+2;CancelSwing(); }
        Say(Health==0?"Você caiu · reiniciando o treino":"Você recebeu "+damage+" de dano");
    }
    public bool CanFight => (Survival ? !Survival.BlocksMovement : Equipped) && Health>0 && !hero.catalog &&
        (Application.isBatchMode || (Application.isFocused && Cursor.lockState==CursorLockMode.Locked));
    public void Tick(Keyboard kb, Mouse mouse) {
        if (!Survival && (kb.tKey.wasPressedThisFrame || (Health==0 && Time.time>=defeatUntil))){Restart();return;}
        if (Health==0)return;
        if (kb.vKey.wasPressedThisFrame)ToggleMode();
        if (kb.spaceKey.wasPressedThisFrame && Time.time>=evadeReady){
            var local=new Vector3((kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0),0,(kb.wKey.isPressed?1:0)-(kb.sKey.isPressed?1:0));
            if(local.sqrMagnitude==0)local=Vector3.back;
            evadeDirection=Quaternion.Euler(0,hero.view.transform.eulerAngles.y,0)*local.normalized;
            evadeUntil=Time.time+.19f;evadeReady=Time.time+1.65f;
            CancelSwing();Say("Esquiva");
        }
        if(Time.time<evadeUntil){motor.Move(evadeDirection*6.2f*Time.deltaTime);return;}
        if (Target && (!Target.Alive || (Target.Center-hero.Eyes).sqrMagnitude>22*22))Target=null;
        if (kb.tabKey.wasPressedThisFrame)CycleTarget();
        if (mouse.leftButton.wasPressedThisFrame)BeginAttack(false);
        else if(mouse.rightButton.wasPressedThisFrame)BeginAttack(true);
        if(!attacking)return;
        float elapsed=Time.time-began;
        float duration=wide ? .64f:.34f;
        float t=Mathf.Clamp01(elapsed/duration);
        hero.body.rotation=Quaternion.LookRotation(swingDirection);
        float arc=Mathf.Sin(Mathf.PI*t);
        if(!Survival || wide)hero.hand.localRotation=grip*Quaternion.Euler(-55*arc,(wide?100:36)*Mathf.Sin(2*Mathf.PI*t)*arc,18*arc);
        if(!resolved && elapsed>=(wide ? .23f:.10f)){resolved=true;Resolve();}
        if(t>=1)CancelSwing();
    }
    void LateUpdate() {
        if(!Equipped || !attacking || !upperArm || (Survival && !wide))return;
        float phase=Mathf.Clamp01((Time.time-began)/(wide ? .64f : .34f));
        float swing=Mathf.Sin(phase*Mathf.PI);
        upperArm.rotation=Quaternion.AngleAxis(-37*swing,hero.body.right)*
            Quaternion.AngleAxis((wide ? 38 : 18)*Mathf.Sin(2*Mathf.PI*phase)*swing,Vector3.up)*upperArm.rotation;
    }
    void Say(string message){notice=message;eventUntil=Time.time+1.1f;}
    public string Status {
        get {
            int alive=0;foreach(var z in zombies)if(z && z.Alive)alive++;
            var shown=TargetMode?Target:lastHit;
            string who=shown && shown.Alive ? "   |   "+shown.name+"  "+shown.Health+"/64" : "";
            return "Zumbis "+alive+"/"+zombies.Count+who;
        }
    }
    public string Hint {
        get {
            if (Time.time<eventUntil)return notice;
            if (!zombies.Exists(z=>z && z.Alive))return Survival?"O bosque está quieto":"Treino concluído · T para repetir";
            if (Time.time<evadeReady && Time.time>=sweepReady)return "Esquiva em "+(evadeReady-Time.time).ToString("0.0")+" s";
            if (Time.time<sweepReady)return "Varredura em "+(sweepReady-Time.time).ToString("0.0")+" s";
            return TargetMode?"Tab · Alternar alvo":"Aponte a câmera e golpeie";
        }
    }
    void OnDestroy(){foreach(var z in zombies)if(z)Destroy(z.gameObject);}
}
}
