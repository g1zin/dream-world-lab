#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace Clareira {
public partial class JoineryPlayCheck {
    partial void ExtendCabin(Transform first,ref IEnumerator steps){steps=Cabin(first);}
    RaycastHit Probe(TimberPiece owner,Vector3 spot,Vector3 normal){
        var ray=new Ray(spot+normal*.48f,-normal);
        var hits=Physics.RaycastAll(ray,1.4f,1<<Joinery.StructureLayer,QueryTriggerInteraction.Ignore);
        foreach(var hit in hits.OrderBy(h=>h.distance))if(hit.collider.GetComponentInParent<TimberPiece>()==owner)return hit;
        throw new Exception("Sem colisão de "+owner.title+" em "+spot);
    }
    TimberPiece Join(TimberPiece support,Kind kind,Vector3 spot,Vector3 normal,int turns=0){
        var def=world.kit.First(t=>t.kind==kind);actor.solver.Reset();
        var hit=Probe(support,spot,normal);
        var pose=actor.solver.Solve(def,hit,0,turns,false);
        string why=actor.solver.Reason(def,pose,spot+normal*2,hit.point);
        Check(actor.solver.Snapped && why=="","encaixar "+kind+" em "+support.title+" "+spot+" "+why);
        Check(world.Place(def,pose),"colocar "+kind);return world.built.Last();
    }
    IEnumerator Cabin(Transform first){
        // Harvest three more trees by normal tool input; test partial resource persistence on a fifth.
        yield return KeyTap(Key.Digit1);
        for(int i=1;i<=4;i++){
            var t=FindObjectsByType<ForestTree>().First(x=>x.stableId=="bosque-"+i.ToString("D3"));
            yield return Fell(t);yield return new WaitForSeconds(1);
            
            int count=i==4?1:3;
            for(int j=0;j<count;j++){var remaining=FindObjectsByType<WoodBundle>().Where(b=>b.record.id.StartsWith(t.stableId)).OrderBy(b=>b.record.id).First();yield return Gather(remaining);}
        }
        yield return KeyTap(Key.Digit2);SetActor(new Vector3(-4,.03f,1));yield return null;
        var a=world.built[0];var b0=world.built[1];
        Func<float,float,float,Vector3> pt=(x,y,z)=>first.TransformPoint(new Vector3(x,y,z));
        var up=Vector3.up;
        var c=Join(a,Kind.Floor,pt(0,0,1.48f),up);
        var d=Join(b0,Kind.Floor,pt(3,0,1.48f),up);
        Check(Vector3.Distance(d.transform.position,pt(3,0,3))<.003f,"base 2 × 2 alinhada");
        var def=world.kit.First(p=>p.kind==Kind.Wall);
        var near=Probe(a,pt(1.47f,0,1.48f),up);
        var initial=actor.solver.Solve(def,near,0,0,false);
        var after=actor.solver.Solve(def,Probe(a,pt(1.48f,0,1.47f),up),0,0,false);
        Check(Vector3.Distance(initial.position,after.position)<.01f,"estabilidade no canto compartilhado");
        var frontDoor=Join(a,Kind.Door,pt(0,0,-1.48f),up);
        yield return Choose(Kind.Wall);
        yield return PlaceHere(pt(3,0,-1.44f));
        var frontWall=world.built.Last();
        var leftA=Join(a,Kind.Wall,pt(-1.48f,0,0),up);
        var leftC=Join(c,Kind.Wall,pt(-1.48f,0,3),up);
        var rightB=Join(b0,Kind.Wall,pt(4.48f,0,0),up);
        var rightD=Join(d,Kind.Wall,pt(4.48f,0,3),up);
        var backC=Join(c,Kind.Wall,pt(0,0,4.48f),up);
        var backD=Join(d,Kind.Wall,pt(3,0,4.48f),up);
        yield return Choose(Kind.Roof);
        yield return PlaceHere(leftA.transform.position+up*2.57f,-18,leftA.transform.eulerAngles.y+180);
        foreach(var eave in new[]{leftC,rightB,rightD})Join(eave,Kind.Roof,eave.transform.position+up*2.6f,up);
        // Choose each wedge's high end toward the central ridge.
        foreach(var end in new[]{frontDoor,frontWall,backC,backD}){
            var center=end.transform.position+up*2.6f;
            var inward=Vector3.Dot(end.transform.right,pt(1.5f,0,1.5f)-end.transform.position);
            Join(end,Kind.Gable,center,up,inward<0?1:0);
        }
        // Test passage at the actual hinged leaf. Orient the player toward the positive world Z side.
        yield return Aim(frontDoor.transform.position+up*1.0f,21);
        yield return KeyTap(Key.E);
        Check(frontDoor.record.open,"E abre a porta");
        var start=actor.transform.position;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
        for(float t=0;t<1.12f;t+=Time.deltaTime)yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
        Check(actor.transform.position.z-start.z>2.2f,"W atravessa a porta");
        SetActor(new Vector3(0,.05f,-2));yield return null;
        yield return Aim(frontWall.transform.position+up*1.12f,17);
        int money=world.State.wood;
        InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right));
        yield return new WaitForSeconds(world.dismantleTime+.15f);
        InputSystem.QueueStateEvent(mouse,new MouseState());yield return null;
        Check(!frontWall && world.State.wood==money+4,"segurar direito reembolsa uma vez");
        var newDoor=Join(b0,Kind.Door,pt(3,0,-1.48f),up);
        world.Door(newDoor);doorId=newDoor.record.id;
        Check(world.Remove(frontDoor),"retirar batente anterior");Join(a,Kind.Wall,pt(0,0,-1.48f),up);
        var porch=Join(b0,Kind.Floor,pt(3,0,-1.48f),up);
        var p1=Join(porch,Kind.Post,pt(1.52f,0,-4.48f),up);
        var p2=Join(porch,Kind.Post,pt(4.48f,0,-4.48f),up);
        var direction=(p2.transform.position-p1.transform.position).normalized;
        int beamTurns=Enumerable.Range(0,4).OrderByDescending(n=>Vector3.Dot(p1.transform.rotation*Quaternion.Euler(0,90*n,0)*Vector3.right,direction)).First();
        var beam=Join(p1,Kind.Beam,p1.transform.position+up*2.6f,up,beamTurns);
        Check(Vector3.Distance(beam.transform.position+beam.transform.right*1.5f,p2.transform.position+up*2.6f)<.02f,"viga entre pilares");
        // Lantern uses the beam center.
        Join(beam,Kind.Lantern,beam.transform.position+up*.17f,up);
        foreach(var renderer in FindObjectsByType<Renderer>()){
            foreach(var mat in renderer.sharedMaterials)CheckMaterial(mat,renderer);
        }
        Check(GraphicsSettings.currentRenderPipeline!=null,"pipeline ativo "+GraphicsSettings.currentRenderPipeline.name);
        actor.Select(-1);yield return null;
        Capture(pt(1.5f,1.6f,1.1f),first.rotation);
        reloadWood=world.State.wood;reloadPieces=world.built.Count;reloadLogs=world.State.drops.Count;reloadTrees=world.State.felled.Count;
        string snapshot=JsonUtility.ToJson(world.State);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);yield return null;yield return null;
        world=FindAnyObjectByType<Settlement>();actor=FindAnyObjectByType<Woodsman>();
        Check(world.State.wood==reloadWood && world.built.Count==reloadPieces && world.State.drops.Count==reloadLogs && reloadLogs>0 && world.State.felled.Count==reloadTrees && JsonUtility.ToJson(world.State)==snapshot,"recarregar toda a partida");
        Check(world.built.Any(p=>p.record.id==doorId && p.record.open && Quaternion.Angle(p.hinge.localRotation,Quaternion.identity)>90),"dobradiça restaurada");
        Check(FindObjectsByType<WoodBundle>().Length==reloadLogs,"recursos restantes instanciados");
        var floorPrefab=world.Definition("Floor");var existing=world.built.First(p=>p.kind==Kind.Floor);
        var pose=new Pose(existing.transform.position,existing.transform.rotation);
        Check(actor.solver.Reason(floorPrefab,pose,pose.position+up,pose.position)=="Local ocupado","duplicata bloqueada");
        Check(actor.solver.Reason(floorPrefab,pose,pose.position+up*20,pose.position)=="Fora de alcance","alcance bloqueado");
        var occupied=world.Definition("Wall");var here=new Pose(actor.transform.position,Quaternion.identity);
        Check(actor.solver.Reason(occupied,here,actor.Eyes,here.position)=="Local ocupado","colisão com o jogador");
        var roof=world.built.First(p=>p.kind==Kind.Roof);
        var ridge=roof.transform.TransformPoint(new Vector3(0,1.5f,2.99f));
        var hit=Probe(roof,ridge,up);actor.solver.Reset();
        var matching=actor.solver.Solve(world.Definition("Roof"),hit,0,0,false);
        Check(actor.solver.Snapped && world.built.Any(x=>x.kind==Kind.Roof && Vector3.Distance(x.transform.position,matching.position)<.01f && Quaternion.Angle(x.transform.rotation,matching.rotation)<.1f),"cumeeira encontra a água oposta");
        actor.solver.Reset();actor.solver.Solve(world.Definition("Roof"),hit,45,0,true);Check(!actor.solver.Snapped,"posicionamento livre ignora encaixe");
    }
    void CheckMaterial(Material m,Renderer r){if(!m || !m.shader || !m.shader.isSupported || m.shader.name.Contains("Error"))throw new Exception("Material inválido "+r.name);}
    void Capture(Vector3 point,Quaternion basis){
        var camera=new GameObject("Fotografia").AddComponent<Camera>();camera.CopyFrom(actor.view);
        camera.transform.position=point+basis*new Vector3(-9.7f,6.5f,-12.8f);camera.transform.LookAt(point);camera.fieldOfView=36;
        var rt=RenderTexture.GetTemporary(1440,900,24);camera.targetTexture=rt;camera.Render();
        var prev=RenderTexture.active;RenderTexture.active=rt;
        var pic=new Texture2D(1440,900,TextureFormat.RGB24,false);pic.ReadPixels(new Rect(0,0,1440,900),0,0);pic.Apply();
        File.WriteAllBytes(Path.Combine(Application.dataPath,"../ArtSource/Cabana.png"),pic.EncodeToPNG());RenderTexture.active=prev;
        camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Destroy(pic);Destroy(camera.gameObject);
    }
}
}
#endif





