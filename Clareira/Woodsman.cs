using UnityEngine;
using UnityEngine.InputSystem;
namespace Clareira {
public sealed class Woodsman : MonoBehaviour {
    public Settlement world;
    public Transform body,hand,axe,hammer;
    public Animator animator;
    public Camera view;
    public WoodHud hud;
    public float speed=3.4f,sensitivity=.14f;
    public int selected=-1;
    public bool hammerEquipped,catalog;
    public Pose previewPose {get;private set;}
    public string reason {get;private set;}
    public Joinery solver {get;private set;}
    public SwordCombat Combat { get; private set; }
    public FirstNight Survival { get; private set; }
    public void RefreshSkins(){skin=body.GetComponentsInChildren<SkinnedMeshRenderer>();}
    public void Face(float yaw){heading=yaw;body.rotation=Quaternion.Euler(0,yaw,0);}
    CharacterController motor;
    float heading,pitch=12,fall,swing,ready,freeYaw,held;
    const float DefaultDistance = 3.5f;
    float targetDistance = DefaultDistance, cameraDistance = DefaultDistance, zoomVelocity;
    int turns,selectionFrame=-1;
    GameObject ghost,marker;
    Renderer[] ghostRenderers; Material previous;
    TimberPiece highlight;
    Quaternion handRest;
    RaycastHit target;
    bool aimed, dismantled;
    SkinnedMeshRenderer[] skin;
    readonly Collider[] nearby=new Collider[32];
    void Start(){
        motor=GetComponent<CharacterController>();solver=new Joinery(world);
        if(animator)animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        skin=body.GetComponentsInChildren<SkinnedMeshRenderer>();handRest=hand.localRotation;Combat=gameObject.AddComponent<SwordCombat>();Combat.Bind(this);hud.Bind(this);Equip(false);Lock(true);
        CameraPose();
        if(string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CLAREIRA_PLAY_CHECK"))){Survival=gameObject.AddComponent<FirstNight>();Survival.Bind(this);}
    }
    void OnDisable(){Lock(false);if(highlight)highlight.Highlight(false);}
    static void Lock(bool yes){Cursor.lockState=yes?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!yes;}
    public void Equip(bool mallet){
        Combat?.SetEquipped(false);
        hammerEquipped=mallet;axe.gameObject.SetActive(!mallet);hammer.gameObject.SetActive(mallet);
        if(!mallet)Select(-1);
    }
    public void Menu(bool open){
        catalog=open;Lock(!open);selectionFrame=Time.frameCount;
        if(ghost)ghost.SetActive(!open);if(marker)marker.SetActive(false);
        ClearHighlight();hud.Catalog(open);
    }
    public void Select(int i){
        if(ghost){ghost.SetActive(false);Destroy(ghost);} if(marker){marker.SetActive(false);Destroy(marker);}
        selected=i;previous=null;solver?.Reset();turns=0;freeYaw=heading;
        if(catalog)Menu(false);
        selectionFrame=Time.frameCount;
        if(i<0)return;
        var p=world.kit[i];
        ghost=Instantiate(p.gameObject);ghost.name="Prévia · "+p.title;
        foreach(var c in ghost.GetComponentsInChildren<Collider>())c.enabled=false;
        foreach(var l in ghost.GetComponentsInChildren<Light>())l.enabled=false;
        ghostRenderers=ghost.GetComponentsInChildren<Renderer>();
        foreach(var r in ghostRenderers)r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        marker=GameObject.CreatePrimitive(PrimitiveType.Sphere);marker.GetComponent<Collider>().enabled=false;marker.transform.localScale=Vector3.one*.10f;
        marker.GetComponent<Renderer>().sharedMaterial=world.chipMaterial;
    }
    void Update(){
        if(Survival && Survival.BlocksMovement)return;
        var kb=Keyboard.current;var mouse=Mouse.current;if(kb==null||mouse==null)return;
        if(kb.escapeKey.wasPressedThisFrame){if(catalog)Menu(false);else if(selected>=0)Select(-1);else Lock(Cursor.lockState!=CursorLockMode.Locked);return;}
        if(catalog){if(kb.bKey.wasPressedThisFrame)Menu(false);return;}
        if(Cursor.lockState!=CursorLockMode.Locked && Application.isFocused && !Application.isBatchMode){
            if(mouse.leftButton.wasPressedThisFrame)Lock(true);return;
        }
        if(kb.digit1Key.wasPressedThisFrame)Equip(false);
        if(kb.digit2Key.wasPressedThisFrame)Equip(true);
        if(kb.digit3Key.wasPressedThisFrame && !Combat.Equipped){
            Equip(false);axe.gameObject.SetActive(false);swing=0;Combat.SetEquipped(true);ClearHighlight();
        }
        if(hammerEquipped && kb.bKey.wasPressedThisFrame){Menu(true);return;}
        if(kb.rKey.wasPressedThisFrame)world.TwistRope();
        float scroll = mouse.scroll.ReadValue().y;
        bool rotatePiece = hammerEquipped && selected >= 0 && !kb.leftCtrlKey.isPressed && !kb.rightCtrlKey.isPressed;
        if (!rotatePiece && scroll != 0f) {
            if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer)) scroll /= 120f;
            targetDistance = Mathf.Clamp(targetDistance - .75f * scroll, 0f, 8f);
        }
        Vector2 delta=mouse.delta.ReadValue()*sensitivity;
        heading+=delta.x;pitch=Mathf.Clamp(pitch-delta.y,-76,78);
        var move=new Vector3((kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0),0,(kb.wKey.isPressed?1:0)-(kb.sKey.isPressed?1:0));
        var walk=Quaternion.Euler(0,heading,0)*Vector3.ClampMagnitude(move,1);
        if(Combat.Equipped && Combat.Health==0)walk=Vector3.zero;
        fall=motor.isGrounded?-2:fall-18*Time.deltaTime;
        motor.Move((walk*speed+fall*Vector3.up)*Time.deltaTime);
        body.rotation=Quaternion.Euler(0,heading,0);
        if(animator)animator.SetFloat("Speed",walk.magnitude,.1f,Time.deltaTime);
        CameraPose();
        if(Combat.Equipped){Combat.Tick(kb,mouse);hud.DrawCombat(Combat);return;}
        Ray ray=view.ViewportPointToRay(new Vector3(.5f,.5f));
        aimed=Physics.Raycast(ray,out target,32,Joinery.AimMask,QueryTriggerInteraction.Ignore);
        bool active=aimed && Vector3.Distance(Eyes,target.point)<=world.useRange;
        var tree=aimed?target.collider.GetComponentInParent<ForestTree>():null;
        var drop=active?target.collider.GetComponentInParent<WoodBundle>():null;
        var piece=aimed?target.collider.GetComponentInParent<TimberPiece>():null;
        if(!drop && !(active && piece && piece.hinge))drop=NearbyWood();
        bool chopping=tree && Vector3.Distance(Eyes,target.point)<=world.axeRange;
        string prompt="";
        var reeds=active?target.collider.GetComponentInParent<FiberReeds>():null;
        var lift=active && piece?piece.GetComponent<CanopyLift>():null;
        if(reeds){
            bool ready=reeds.Ready(world);
            prompt=ready?"E · Colher 6 fibras":"Junco rebrotando";
            if(ready && kb.eKey.wasPressedThisFrame && world.Gather(reeds))Survival?.Gesture("Harvest");
        }else if(lift){
            prompt=lift.Moving?"Elevador em movimento":"E · Acionar elevador";
            if(!lift.Moving && kb.eKey.wasPressedThisFrame)world.Door(piece);
        }else if(drop){prompt="E · Recolher madeira";if(kb.eKey.wasPressedThisFrame)world.Collect(drop);}
        else if(active && piece && piece.hinge){prompt=piece.record.open?"E · Fechar porta":"E · Abrir porta";if(kb.eKey.wasPressedThisFrame)world.Door(piece);}
        if(!hammerEquipped && chopping){
            prompt="Clique · Cortar árvore";
            if(mouse.leftButton.wasPressedThisFrame && Time.time>=ready){if(Survival){if(Survival.Chop(tree,target.point))ready=Time.time+.85f;}else{Strike();world.Chop(tree,target.point,tree.transform.position-transform.position);}}
        }
        if(!mouse.rightButton.isPressed)dismantled=false;
        bool dismantling=!dismantled && hammerEquipped && piece && Vector3.Distance(Eyes,target.point)<=world.buildRange && mouse.rightButton.isPressed;
        if(dismantling){
            if(highlight!=piece){ClearHighlight();highlight=piece;piece.Highlight(true);}
            held+=Time.deltaTime;prompt="Desmontando · "+Mathf.Min(100,Mathf.RoundToInt(held/world.dismantleTime*100))+"%";
            if(held>=world.dismantleTime){dismantled=world.Remove(piece);ClearHighlight();}
        } else ClearHighlight();
        if(hammerEquipped && selected>=0){

            if(rotatePiece && scroll!=0){int step=scroll>0?1:-1;turns+=step;freeYaw+=step*world.rotationStep;}
            bool free=kb.leftShiftKey.isPressed||kb.rightShiftKey.isPressed;
            Preview(free,dismantling);
            if(!dismantling && mouse.leftButton.wasPressedThisFrame && Time.frameCount>selectionFrame && aimed && reason==""){
                if(world.Place(world.kit[selected],previewPose))Strike();
            }
        }
        if(swing>0){swing=Mathf.Max(0,swing-Time.deltaTime*3.6f);hand.localRotation=handRest*Quaternion.Euler(-72*Mathf.Sin((1-swing)*Mathf.PI),0,0);}
        hud.Draw(world.State.wood,prompt,hammerEquipped,selected,selected>=0?reason:"",piece && !dismantling && aimed && Vector3.Distance(Eyes,target.point)<=world.buildRange);
    }
    WoodBundle NearbyWood(){
        float best=Mathf.Min(world.useRange,1.8f);WoodBundle found=null;
        int n=Physics.OverlapSphereNonAlloc(transform.position+Vector3.up*.35f,best,nearby,1,QueryTriggerInteraction.Ignore);
        for(int i=0;i<n;i++){
            var b=nearby[i].GetComponentInParent<WoodBundle>();if(!b)continue;
            var center=nearby[i].bounds.center;float d=Vector3.Distance(center,transform.position+Vector3.up*.35f);
            if(d>=best)continue;
            if(Physics.Linecast(Eyes,center,out var block,Joinery.AimMask,QueryTriggerInteraction.Ignore) && block.collider!=nearby[i])continue;
            best=d;found=b;
        }
        return found;
    }
    void Strike(){swing=1;ready=Time.time+.32f;}
    void ClearHighlight(){if(highlight)highlight.Highlight(false);highlight=null;held=0;}
    public Vector3 Eyes=>transform.position+Vector3.up*1.42f;
    void CameraPose(){
        var rot=Quaternion.Euler(pitch,heading,0);
        // Cast from the eyes along the entire shoulder boom, including the lateral offset.
        cameraDistance = Mathf.SmoothDamp(cameraDistance, targetDistance, ref zoomVelocity, .07f);
        if (targetDistance == 0f && cameraDistance < .005f) cameraDistance = zoomVelocity = 0f;
        float shoulder = Mathf.Clamp01(cameraDistance / DefaultDistance);
        Vector3 pivot = Eyes + Vector3.up * (.19f * (1f - shoulder));
        var boom = rot * new Vector3(.52f * shoulder, .23f * shoulder, -cameraDistance);
        var length=boom.magnitude;
        if(length > 0f && Physics.SphereCast(pivot,.16f,boom.normalized,out var h,length,Joinery.AimMask,QueryTriggerInteraction.Ignore))length=Mathf.Max(0f,h.distance-.06f);
        view.transform.SetPositionAndRotation(pivot+boom.normalized*length,rot);
        foreach(var r in skin)r.shadowCastingMode=length<.8f?UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly:UnityEngine.Rendering.ShadowCastingMode.On;
    }
    void Preview(bool free,bool hide){
        ghost.SetActive(aimed && !hide);marker.SetActive(false);reason="Fora de alcance";
        if(!aimed || hide)return;
        var def=world.kit[selected];
        previewPose=solver.Solve(def,target,freeYaw,turns,free);
        reason=solver.Reason(def,previewPose,Eyes,target.point);
        if(!solver.Snapped && !free && !TimberPiece.Grounded(def.kind) && reason=="")reason="Mire em um encaixe";
        if(def.kind==Kind.Floor && !solver.Snapped && !free && target.collider.gameObject.layer!=Joinery.TerrainLayer && reason=="")reason="Mire no terreno ou na borda";
        ghost.transform.SetPositionAndRotation(previewPose.position,previewPose.rotation);
        var mat=reason==""?world.validGhost:world.invalidGhost;
        if(mat!=previous){foreach(var r in ghostRenderers){var slots=r.sharedMaterials;for(int j=0;j<slots.Length;j++)slots[j]=mat;r.sharedMaterials=slots;}previous=mat;}
        if(solver.Snapped){marker.transform.position=solver.Marker;marker.SetActive(true);}
    }
}
}



