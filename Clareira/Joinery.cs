using UnityEngine;
namespace Clareira {
public sealed class Joinery {
    public const int TerrainLayer=10, StructureLayer=11, OccupancyLayer=9, PlayerLayer=8;
    public const int AimMask=(1<<0)|(1<<TerrainLayer)|(1<<StructureLayer);
    readonly Settlement world;
    TimberPiece lastOwner;
    int lastSocket=-1;
    public bool Snapped {get;private set;}
    public Vector3 Marker {get;private set;}
    public Joinery(Settlement settlement){world=settlement;}
    public void Reset(){lastOwner=null;lastSocket=-1;}
    public Pose Solve(TimberPiece def,RaycastHit hit,float yaw,int turns,bool free){
        var q=Quaternion.Euler(0,yaw,0);
        var pose=new Pose(hit.point+(TimberPiece.IsFloor(def.kind)?Vector3.up*.18f:Vector3.zero),q);
        float best=float.PositiveInfinity;
        var owner=hit.collider.GetComponentInParent<TimberPiece>();
        TimberPiece chosen=null;int index=-1;
        Snapped=false;Marker=hit.point;
        if(def.kind==Kind.TreeDeck){
            var tree=hit.collider.GetComponentInParent<CanopyTree>();
            if(!tree)return pose;
            var radial=hit.point-tree.transform.position;
            int face=Mathf.RoundToInt(Mathf.Atan2(radial.x,radial.z)*Mathf.Rad2Deg/90)+turns;
            var direction=Quaternion.Euler(0,90*face,0);
            Snapped=true;Marker=tree.transform.position+Vector3.up*5+direction*Vector3.forward*1.2f;
            return new Pose(Marker+direction*Vector3.forward*1.5f,direction);
        }
        if(!free || def.kind==Kind.Lift || def.kind==Kind.RopeBridge){
            foreach(var p in world.built){
                if((p.transform.position-hit.point).sqrMagnitude>40)continue;
                for(int i=0;i<p.sockets.Length;i++){
                    var s=p.sockets[i];
                    var r=p.transform.rotation*Quaternion.Euler(0,s.yaw,0);
                    var center=p.transform.TransformPoint(s.local);
                    var along=r*Vector3.right;
                    var nearest=center+along*Mathf.Clamp(Vector3.Dot(hit.point-center,along),-s.halfWidth,s.halfWidth);
                    float d=Vector3.Distance(nearest,hit.point);
                    if(d>world.socketRange)continue;
                    if(def.kind==Kind.Lift && (Mathf.Abs(center.y-5f)>.03f || s.type!=Joint.FloorEdge))continue;
                    float width=Width(def.kind);
                    if(def.kind==Kind.HalfFloor && (turns&1)!=0)width=3f;
                    if(width==1.5f && s.halfWidth>1.4f)center+=along*(Vector3.Dot(hit.point-center,along)>=0?.75f:-.75f);
                    if(!Candidate(def.kind,s.type,center,r,p.transform.rotation,turns,out var candidate))continue;
                    float score=d-(owner==p?.065f:0)-(p==lastOwner && i==lastSocket?world.hysteresis:0);
                    if(score>=best-.0001f)continue;
                    best=score;pose=candidate;chosen=p;index=i;Marker=nearest;
                }
            }
        }
        lastOwner=chosen;lastSocket=index;Snapped=chosen!=null;return pose;
    }
    static float Width(Kind k){
        switch(k){
        case Kind.NarrowRoof: case Kind.HalfFloor: case Kind.SmallFloor: case Kind.NarrowWall:
        case Kind.ShortBeam: case Kind.Stairs: case Kind.ShortStairs: case Kind.Rail: case Kind.Wicket:return 1.5f;
        default:return 3f;
        }
    }
    static bool Candidate(Kind k,Joint t,Vector3 at,Quaternion r,Quaternion parentRotation,int turns,out Pose result){
        var normal=r*Vector3.forward;
        var up=Vector3.up; result=new Pose(at,r);
        if(t==Joint.FloorEdge && (k==Kind.Lift || k==Kind.RopeBridge)){
            result.position+=normal*(k==Kind.Lift?1f:1.5f);return true;
        }
        bool fence=k==Kind.Fence || k==Kind.Wicket;
        float pieceWidth=Width(k);
        bool roof=k==Kind.Roof || k==Kind.NarrowRoof || k==Kind.Hip || k==Kind.Valley;
        if(TimberPiece.IsFloor(k) && (t==Joint.FloorEdge || t==Joint.Head)){
            result.rotation*=Quaternion.Euler(0,turns*90,0);
            float depth=k==Kind.SmallFloor || (k==Kind.HalfFloor && (turns&1)!=0)?1.5f:3f;
            result.position+=normal*(depth*.5f)+up*(t==Joint.Head?.18f:0);return true;
        }
        if(t==Joint.FloorEdge && (k==Kind.Stairs || k==Kind.ShortStairs)){
            if((turns&1)!=0){
                float scale=k==Kind.Stairs?1f:.5f;
                result.position+=normal*(3f*scale)-up*(2.6f*scale);
                result.rotation*=Quaternion.Euler(0,180,0);
            }
            return true;
        }
        if((t==Joint.End || t==Joint.Corner) && k==Kind.Brace){
            result.rotation*=Quaternion.Euler(0,turns*90,0);return true;
        }
        if(k==Kind.ShortPost)k=Kind.Post;
        if(k==Kind.NarrowWall || k==Kind.Window || k==Kind.DoubleGate || k==Kind.Rail || k==Kind.Fence || k==Kind.Wicket)k=Kind.Wall;
        if(t==Joint.FenceEnd && fence){
            result.rotation*=Quaternion.Euler(0,90*turns,0);
            result.position+=result.rotation*Vector3.right*pieceWidth*.5f;return true;
        }
        bool shortBeam=k==Kind.ShortBeam;
        if(shortBeam)k=Kind.Beam;
        switch(t){
        case Joint.FloorEdge:

            if(k==Kind.Wall||k==Kind.Half||k==Kind.Door||k==Kind.Beam){result.rotation*=Quaternion.Euler(0,turns*180,0);return true;}
            break;
        case Joint.Corner:
        case Joint.End:
            if(k==Kind.Post)return true;
            if(k==Kind.Beam){result.rotation*=Quaternion.Euler(0,turns*90,0);result.position+=result.rotation*Vector3.right*(shortBeam?.75f:1.5f);return true;}
            
            break;
        case Joint.Head:
            if(roof){result.rotation*=Quaternion.Euler(0,180+(k==Kind.Hip || k==Kind.Valley?90:180)*turns,0);return true;}
            if(k==Kind.Gable||k==Kind.Beam||k==Kind.Half){result.rotation*=Quaternion.Euler(0,180*turns,0);return true;}
            break;
        case Joint.Hook:
            if(k==Kind.Lantern)return true;
            break;
        case Joint.Ridge:
            if(roof){result.position+=normal*3-up*1.5f;result.rotation*=Quaternion.Euler(0,180,0);return true;}
            break;
        case Joint.CrossRoofSide:
        case Joint.RoofSide:
            if(roof){
                var slope=t==Joint.CrossRoofSide?parentRotation*Quaternion.Euler(0,90,0):parentRotation;
                bool rightSide=Vector3.Dot(normal,slope*Vector3.right)>0;
                bool turnCorner=(k==Kind.Hip && rightSide) || (k==Kind.Valley && !rightSide);
                result.position+=normal*(Width(k)*.5f);
                result.rotation=turnCorner?slope*Quaternion.Euler(0,-90,0):slope;
                // Choose the eave that reproduces the pitch of the source.
                result.position-=result.rotation*Vector3.forward*1.5f+up*.75f;return true;}
            break;
        }
        return false;
    }
    public string Reason(TimberPiece def,Pose pose,Vector3 eyes,Vector3 contact){
        if((def.kind==Kind.TreeDeck || def.kind==Kind.Lift || def.kind==Kind.RopeBridge) && !Snapped)
            return def.kind==Kind.TreeDeck?"Mire no tronco de uma árvore gigante":def.kind==Kind.Lift?"Mire na borda de um piso a 5 m":"Mire na borda de um piso";
        if(world.State.rope<def.ropeCost)return "Cordas insuficientes";
        if(!world.writable)return "Save indisponível";
        if(Vector3.Distance(eyes,contact)>world.buildRange || Vector3.Distance(eyes,pose.position)>world.buildRange)return "Fora de alcance";
        if(world.State.wood<def.cost)return "Madeira insuficiente";
        foreach(var p in world.built){
            if(Vector3.SqrMagnitude(p.transform.position-pose.position)>.008f)continue;
            float angle=Mathf.Abs(Vector3.Dot(p.transform.right,pose.rotation*Vector3.right));
            if(p.kind==def.kind && (def.kind==Kind.Floor||angle>.992f))return "Local ocupado";
        }
        foreach(var v in def.occupancy){
            var center=pose.position+pose.rotation*v.center;
            var rot=pose.rotation*Quaternion.Euler(v.pitch,0,0);
            float bottom=center.y-(Mathf.Abs(Mathf.Sin(v.pitch*Mathf.Deg2Rad))*v.size.z+Mathf.Abs(Mathf.Cos(v.pitch*Mathf.Deg2Rad))*v.size.y)*.5f;
            if(bottom<-.025f)return "Local ocupado";
            int mask=(1<<OccupancyLayer)|(1<<PlayerLayer)|1;
            if(Physics.CheckBox(center,v.size*.5f,rot,mask,QueryTriggerInteraction.Collide))return "Local ocupado";
        }
        return "";
    }
}
}



