#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace Clareira {
public partial class JoineryPlayCheck : MonoBehaviour {
    Woodsman actor;
    Settlement world;
    Keyboard keyboard;
    Mouse mouse;
    int reloadWood, reloadPieces, reloadLogs, reloadTrees;
    float cameraPitch=12,cameraYaw;
    string doorId;
    bool full,finished;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap(){
        var mode=Environment.GetEnvironmentVariable("CLAREIRA_PLAY_CHECK");
        if(string.IsNullOrEmpty(mode))return;
        Settlement.TestSlot=Environment.GetEnvironmentVariable("CLAREIRA_TEST_SLOT");
        var go=new GameObject("Play Mode · verificação");DontDestroyOnLoad(go);go.AddComponent<JoineryPlayCheck>().full=mode=="cabin";
    }
    void Start(){
        Application.runInBackground=true;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
        Application.logMessageReceived+=OnError;
        StartCoroutine(Watch());StartCoroutine(Run());
    }
    void OnDestroy(){Application.logMessageReceived-=OnError;}
    void OnError(string msg,string stack,LogType type){if(stack.Contains("UnityEditor.Search.SearchInit"))return;if(!finished && (type==LogType.Exception || type==LogType.Error)){finished=true;EditorApplication.delayCall+=()=>EditorApplication.Exit(3);}}
    IEnumerator Watch(){yield return new WaitForSecondsRealtime(140);if(!finished)throw new Exception("Tempo de teste excedido");}
    void Check(bool ok,string what){if(!ok)throw new Exception("CHECK FAILED "+what);Debug.Log("CHECK OK "+what);}
    IEnumerator KeyTap(Key key){InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;}
    IEnumerator Click(){InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));yield return null;InputSystem.QueueStateEvent(mouse,new MouseState());yield return null;}
    void SetActor(Vector3 pos){
        var cc=actor.GetComponent<CharacterController>();cc.enabled=false;actor.transform.position=pos;cc.enabled=true;Physics.SyncTransforms();
    }
    IEnumerator Aim(Vector3 pos,float pitch=34,float yaw=0){
        var delta=(cameraPitch-pitch)/actor.sensitivity;
        cameraPitch=pitch;
        InputSystem.QueueStateEvent(mouse,new MouseState{delta=new Vector2(Mathf.DeltaAngle(cameraYaw,yaw)/actor.sensitivity,delta)});
        // Camera shoulder is 0.52 m right and 0.23 m above the view axis.
        float angle=pitch*Mathf.Deg2Rad;
        float dz=(1.42f-pos.y+.23f/Mathf.Cos(angle))/Mathf.Tan(angle);
        cameraYaw=yaw;var offset=Quaternion.Euler(0,yaw,0)*new Vector3(.52f,0,dz);
        SetActor(new Vector3(pos.x-offset.x,.015f,pos.z-offset.z));
        yield return null;yield return null;
    }
    IEnumerator Choose(Kind kind){
        yield return KeyTap(Key.B);Check(actor.catalog,"catálogo aberto");
        var prefab=world.kit.First(p=>p.kind==kind);
        var button=FindObjectsByType<Button>().First(b=>b.name==prefab.title);
        var before=world.built.Count;Canvas.ForceUpdateCanvases();
        var rect=(RectTransform)button.transform;
        var cursor=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
        InputSystem.QueueStateEvent(mouse,new MouseState{position=cursor});yield return null;
        InputSystem.QueueStateEvent(mouse,new MouseState{position=cursor}.WithButton(MouseButton.Left));yield return null;
        InputSystem.QueueStateEvent(mouse,new MouseState{position=cursor});yield return null;yield return null;
        Check(!actor.catalog && world.built.Count==before && world.kit[actor.selected]==prefab,"seleção sem colocar "+kind);
    }
    IEnumerator Fell(ForestTree t){
        yield return Aim(t.transform.position+Vector3.up*1.15f,18);yield return new WaitForSeconds(.38f);
        for(int i=0;i<world.blows;i++){yield return Click();yield return new WaitForSeconds(.37f);}
        var ray=actor.view.ViewportPointToRay(new Vector3(.5f,.5f));Physics.Raycast(ray,out var probe,32,Joinery.AimMask,QueryTriggerInteraction.Ignore);
        Check(world.State.felled.Contains(t.stableId),"queda única "+t.stableId+" golpes "+t.hits+" mira "+probe.collider+" jogador "+actor.transform.position+" alvo "+t.transform.position+" camera "+actor.view.transform.eulerAngles);
    }
    IEnumerator Gather(WoodBundle b){
        var amount=b.record.amount;var old=world.State.wood;yield return Aim(b.transform.position+Vector3.up*.19f,48);
        yield return KeyTap(Key.E);
        for(int side=0;side<4 && world.State.wood==old;side++){SetActor(b.transform.position+Quaternion.Euler(0,90*side,0)*Vector3.back*.80f+Vector3.up*.03f);yield return null;yield return KeyTap(Key.E);}
        var ray=actor.view.ViewportPointToRay(new Vector3(.5f,.5f));Physics.Raycast(ray,out var h,20,Joinery.AimMask,QueryTriggerInteraction.Ignore);
        if(world.State.wood==old){
            Physics.Linecast(actor.Eyes,b.GetComponent<Collider>().bounds.center,out var bh,Joinery.AimMask,QueryTriggerInteraction.Ignore);
            Debug.Log("PICKUP DEBUG player="+actor.transform.position+" drop="+b.transform.position+" bounds="+b.GetComponent<Collider>().bounds+" los="+bh.collider+" camera="+actor.view.transform.position+" controller="+actor.GetComponent<CharacterController>().bounds+" mask0="+string.Join(",",Physics.OverlapSphere(actor.transform.position+Vector3.up*.35f,1.8f,1).Select(c=>c.name))+" hud="+FindObjectsByType<Text>().First(t=>t.name=="Interação").text);
        }
        Check(world.State.wood==old+amount,"recolher "+amount+" saldo="+world.State.wood+" alvo="+h.collider);
    }
    IEnumerator PlaceHere(Vector3 at,float pitch=38,float yaw=0){
        yield return Aim(at,pitch,yaw);
        Check(actor.reason=="","prévia válida "+world.kit[actor.selected].kind+" "+actor.reason+" pose "+actor.previewPose.position+" target "+at);
        var shown=actor.previewPose;int n=world.built.Count;yield return Click();
        Check(world.built.Count==n+1 && Vector3.Distance(world.built[n].transform.position,shown.position)<.001f && Quaternion.Angle(shown.rotation,world.built[n].transform.rotation)<.05f,"confirmar pose da prévia");
    }
    IEnumerator Run(){
        yield return null;yield return null;
        actor=FindAnyObjectByType<Woodsman>();world=actor.world;
        if(Environment.GetEnvironmentVariable("CLAREIRA_PLAY_CHECK")=="combat"){
            yield return CombatTrial();Debug.Log("COMBAT PLAY CHECK PASSED");finished=true;EditorApplication.Exit(0);yield break;
        }
        if(Environment.GetEnvironmentVariable("CLAREIRA_PLAY_CHECK")=="canopy"){
            yield return CanopyTrip();Debug.Log("CANOPY PLAY CHECK PASSED");finished=true;EditorApplication.Exit(0);yield break;
        }
        if(Environment.GetEnvironmentVariable("CLAREIRA_PLAY_CHECK")=="photo"){
            var origin=world.built[0].transform;SetActor(origin.TransformPoint(new Vector3(2.6f,.20f,-2.8f)));
            yield return new WaitForSeconds(.6f);
            var anim=actor.animator;
            foreach(var bone in new[]{HumanBodyBones.Head,HumanBodyBones.Hips,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot})Debug.Log("POSE "+bone+" relative="+(anim.GetBoneTransform(bone).position-actor.transform.position)+" scale="+anim.transform.lossyScale);
            foreach(var clip in anim.GetCurrentAnimatorClipInfo(0))Debug.Log("CLIP "+clip.clip.name+" weight "+clip.weight+" human="+clip.clip.humanMotion);
            Capture(origin.TransformPoint(new Vector3(1.5f,1.6f,1.1f)),origin.rotation);
            Debug.Log("PHOTO READY");finished=true;EditorApplication.Exit(0);yield break;
        }
        Check(world.State.wood==0 && world.built.Count==0,"clareira vazia");
        yield return KeyTap(Key.Digit2);yield return Choose(Kind.Floor);yield return Aim(new Vector3(4,0,2));
        Check(actor.reason=="Madeira insuficiente","saldo zero bloqueia prévia");yield return Click();
        Check(world.built.Count==0 && world.State.wood==0,"tentativa bloqueada preserva inventário");yield return KeyTap(Key.Digit1);
        var tree=FindObjectsByType<ForestTree>().First(t=>t.stableId=="bosque-000");
        yield return Fell(tree);yield return new WaitForSeconds(1.1f);
        foreach(var b in FindObjectsByType<WoodBundle>().OrderBy(x=>x.record.id).ToArray())yield return Gather(b);
        yield return KeyTap(Key.Digit2);yield return Choose(Kind.Floor);
        var baseAt=new Vector3(4,0,2);
        yield return Aim(baseAt);InputSystem.QueueStateEvent(mouse,new MouseState{scroll=new Vector2(0,120)});yield return null;yield return null;
        yield return PlaceHere(baseAt);
        var first=world.built[0].transform;
        Check(Mathf.Abs(Mathf.DeltaAngle(first.eulerAngles.y,15))<.2f,"primeiro piso diagonal");
        yield return PlaceHere(first.TransformPoint(new Vector3(1.47f,0,0)));
        Check(Vector3.Distance(world.built[1].transform.position,first.TransformPoint(Vector3.right*3))<.005f,"dois pisos pela borda");
        if(full)yield return FullCabin(first);
        Debug.Log("PLAY CHECK PASSED "+(full?"cabin":"slice"));finished=true;EditorApplication.Exit(0);
    }
    IEnumerator FullCabin(Transform first){return CabinSteps(first);}
    IEnumerator CabinSteps(Transform first){IEnumerator steps=null;ExtendCabin(first,ref steps);if(steps!=null)yield return steps;}
    partial void ExtendCabin(Transform first,ref IEnumerator steps);
}
}
#endif











