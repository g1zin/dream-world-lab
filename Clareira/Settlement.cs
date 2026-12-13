using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Clareira {
[Serializable] public class PieceRecord {public string id,kind; public Vector3 pos; public Quaternion rot; public bool open; public int paid,paidRope;}
[Serializable] public class DropRecord {public string id; public Vector3 pos; public int amount;}
[Serializable] public class ForestSave {
    public int version=1,wood,fiber,rope;
    public Expedition journey = new Expedition();
    public List<ReedHarvest> reeds=new List<ReedHarvest>();
    public List<string> felled=new List<string>();
    public List<DropRecord> drops=new List<DropRecord>();
    public List<PieceRecord> pieces=new List<PieceRecord>();
}
public class Settlement : MonoBehaviour {
    public TimberPiece[] kit;
    public WoodBundle bundlePrefab;
    public Material chipMaterial,validGhost,invalidGhost;
    [Min(1)] public int blows=3, timberPerTree=24;
    [Min(.5f)] public float axeRange=3.1f, useRange=3.2f, buildRange=8, socketRange=1.25f;
    [Range(.01f,.5f)] public float hysteresis=.16f;
    [Range(1,90)] public float rotationStep=15;
    [Min(.1f)] public float dismantleTime=.7f;
    public static string TestSlot;
    public string SavePath=>Path.Combine(Application.persistentDataPath,TestSlot??PlayerPrefs.GetString("DW.ActiveSlot","clareira-v1.json"));
    public ForestSave State {get;private set;}=new ForestSave();
    public readonly List<TimberPiece> built=new List<TimberPiece>();
    public bool writable=true;
    void Awake(){
        if(File.Exists(SavePath)){
            try{State=Read(SavePath);}
            catch(Exception e){
                Debug.LogWarning("Leitura do save: "+e.Message);
                try{State=Read(SavePath+".bak");}
                catch{writable=false;Debug.LogError("Não foi possível ler a partida.");return;}
            }
        }
        foreach(var t in FindObjectsByType<ForestTree>())if(State.felled.Contains(t.stableId))t.Fell();
        foreach(var d in State.drops)SpawnDrop(d);
        foreach(var p in State.pieces)SpawnPiece(p);
    }
    static ForestSave Read(string path){
        var data=JsonUtility.FromJson<ForestSave>(File.ReadAllText(path));
        if(data==null || data.version!=1 || data.pieces==null || data.drops==null || data.felled==null)throw new InvalidDataException();
        data.reeds??=new List<ReedHarvest>();data.journey??=new Expedition();return data;
    }
    public bool SaveJourney() => Commit(()=>{});
    public Action beforeSave;
    bool Commit(Action undo){
        try{
            if(!writable)throw new IOException("Save indisponível");
            beforeSave?.Invoke();
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
            var temp=SavePath+".tmp";
            using(var file=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(file)){writer.Write(JsonUtility.ToJson(State));writer.Flush();file.Flush(true);}
            if(File.Exists(SavePath))File.Replace(temp,SavePath,SavePath+".bak");else File.Move(temp,SavePath);
            return true;
        }catch(Exception e){undo();Debug.LogError("Falha ao salvar: "+e.Message);return false;}
    }
    public bool Gather(FiberReeds plant){
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var old=State.reeds.Find(x=>x.id==plant.id);
        if(old!=null && old.ready>now)return false;
        var next=new ReedHarvest{id=plant.id,ready=now+90};
        if(old!=null)State.reeds.Remove(old);
        State.reeds.Add(next);State.fiber+=6;
        return Commit(()=>{State.fiber-=6;State.reeds.Remove(next);if(old!=null)State.reeds.Add(old);});
    }
    public bool TwistRope(){
        if(State.fiber<3)return false;
        State.fiber-=3;State.rope++;
        return Commit(()=>{State.fiber+=3;State.rope--;});
    }
    public TimberPiece Definition(string kind)=>Array.Find(kit,p=>p.kind.ToString()==kind);
    TimberPiece SpawnPiece(PieceRecord record){
        var prefab=Definition(record.kind);
        if(!prefab)throw new InvalidDataException("Peça desconhecida "+record.kind);
        var p=Instantiate(prefab,record.pos,record.rot,transform);
        p.record=record;p.Open(record.open);built.Add(p);return p;
    }
    public bool Place(TimberPiece prefab,Pose pose){
        if(State.wood<prefab.cost || State.rope<prefab.ropeCost)return false;
        var r=new PieceRecord{id=Guid.NewGuid().ToString("N"),kind=prefab.kind.ToString(),pos=pose.position,rot=pose.rotation,paid=prefab.cost,paidRope=prefab.ropeCost};
        var p=SpawnPiece(r);
        State.pieces.Add(r);State.wood-=r.paid;State.rope-=r.paidRope;
        if(!Commit(()=>{State.wood+=r.paid;State.rope+=r.paidRope;State.pieces.Remove(r);built.Remove(p);p.gameObject.SetActive(false);Destroy(p.gameObject);}))return false;
        Physics.SyncTransforms();return true;
    }
    public bool Remove(TimberPiece p){
        if(!p || !built.Contains(p) || !State.pieces.Remove(p.record))return false;
        State.wood+=p.record.paid;State.rope+=p.record.paidRope;
        if(!Commit(()=>{State.wood-=p.record.paid;State.rope-=p.record.paidRope;State.pieces.Add(p.record);}))return false;
        built.Remove(p);p.gameObject.SetActive(false);Destroy(p.gameObject);return true;
    }
    public void Door(TimberPiece p){
        p.record.open=!p.record.open;
        if(Commit(()=>p.record.open=!p.record.open))p.Open(p.record.open);
    }
    void SpawnDrop(DropRecord d){
        var item=Instantiate(bundlePrefab,d.pos,Quaternion.Euler(0,45+d.pos.x*9,0),transform);item.record=d;
    }
    public bool Collect(WoodBundle b){
        var d=b.record;if(!State.drops.Remove(d))return false;
        State.wood+=d.amount;
        if(!Commit(()=>{State.wood-=d.amount;State.drops.Add(d);}))return false;
        b.gameObject.SetActive(false);Destroy(b.gameObject);return true;
    }
    public void Chop(ForestTree t,Vector3 point,Vector3 away){
        if(State.felled.Contains(t.stableId))return;
        Chips(point);t.hits++;
        if(t.hits<blows){StartCoroutine(Shake(t));return;}
        var dir=Vector3.ProjectOnPlane(away,Vector3.up).normalized;
        if(dir.sqrMagnitude<.1f)dir=Vector3.forward;
        var drops=new List<DropRecord>();
        int count=Mathf.Min(3,timberPerTree);
        for(int i=0;i<count;i++){
            Vector3 at=t.transform.position+dir*(1.1f+i*.65f)+Vector3.Cross(Vector3.up,dir)*(.38f*(i%2==0?1:-1));
            at=ClearDropPosition(at,drops);
            drops.Add(new DropRecord{id=t.stableId+"-"+i,pos=at,amount=timberPerTree/count+(i<timberPerTree%count?1:0)});
        }
        State.felled.Add(t.stableId);State.drops.AddRange(drops);
        if(!Commit(()=>{State.felled.Remove(t.stableId);foreach(var d in drops)State.drops.Remove(d);t.hits--;}))return;
        t.GetComponent<Collider>().enabled=false;
        foreach(var d in drops)SpawnDrop(d);
        StartCoroutine(Fall(t,dir));
    }
    Vector3 ClearDropPosition(Vector3 wanted,List<DropRecord> placed){
        // Keep each pile reachable when a trunk falls toward a rock or a new building.
        var mask=1|(1<<Joinery.StructureLayer)|(1<<Joinery.PlayerLayer);
        for(int i=0;i<100;i++){
            float angle=i*2.399963f;
            var p=wanted+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(.44f*Mathf.Sqrt(i));
            if(!Physics.Raycast(p+Vector3.up*7,Vector3.down,out var ground,16,1<<Joinery.TerrainLayer))continue;
            p.y=ground.point.y;
            if(placed.Exists(d=>(d.pos-p).sqrMagnitude<.85f))continue;
            if(!Physics.CheckSphere(p+Vector3.up*.5f,.68f,mask,QueryTriggerInteraction.Ignore))return p;
        }
        // In an enclosed yard, rest the bundle on the highest solid surface.
        if(Physics.Raycast(wanted+Vector3.up*12,Vector3.down,out var top,24,mask|(1<<Joinery.TerrainLayer),QueryTriggerInteraction.Ignore))wanted.y=top.point.y+.015f;
        return wanted;
    }
    IEnumerator Shake(ForestTree t){
        for(float f=0;f<1;f+=Time.deltaTime*6){
            if(State.felled.Contains(t.stableId))yield break;
            t.crown.localRotation=Quaternion.Euler(0,0,Mathf.Sin(f*Mathf.PI*2)*(1-f)*2);yield return null;
        }
        t.crown.localRotation=Quaternion.identity;
    }
    IEnumerator Fall(ForestTree t,Vector3 dir){
        var axis=Vector3.Cross(Vector3.up,dir);
        for(float f=0;f<1;f+=Time.deltaTime*1.15f){t.crown.rotation=Quaternion.AngleAxis(87*f*f,axis)*t.transform.rotation;yield return null;}
        t.Fell();
    }
    void Chips(Vector3 p){for(int i=0;i<7;i++)StartCoroutine(Chip(p));}
    IEnumerator Chip(Vector3 p){
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.GetComponent<Collider>().enabled=false;
        o.GetComponent<Renderer>().sharedMaterial=chipMaterial;o.transform.localScale=new Vector3(.025f,.035f,.095f);
        var v=UnityEngine.Random.insideUnitSphere*2.1f+Vector3.up*1.6f;
        for(float t=0;t<.32f;t+=Time.deltaTime){o.transform.position=p+v*t+Vector3.down*4.9f*t*t;o.transform.Rotate(10,7,4);yield return null;}Destroy(o);
    }
}
}


