using System;
using UnityEngine;

namespace Clareira {
public enum Kind { Floor, Wall, Half, Door, Post, Beam, Roof, Gable, Lantern, HalfFloor, SmallFloor, NarrowWall, Window, DoubleGate, ShortPost, ShortBeam, Brace, Stairs, ShortStairs, Rail, NarrowRoof, Hip, Valley, Fence, Wicket, TreeDeck, RopeBridge, Lift }
public enum Joint { FloorEdge, Corner, Head, End, Ridge, RoofSide, Hook, FenceEnd, CrossRoofSide }
[Serializable] public struct Socket {
    public Joint type;
    public Vector3 local;
    public float yaw, halfWidth;
    public Socket(Joint t,Vector3 p,float angle,float width=0){type=t;local=p;yaw=angle;halfWidth=width;}
}
[Serializable] public struct Volume {
    public Vector3 center, size;
    public float pitch;
    public Volume(Vector3 c,Vector3 s,float tilt=0){center=c;size=s;pitch=tilt;}
}
public class TimberPiece : MonoBehaviour {
    public Kind kind;
    public string title;
    [Min(0)] public int cost,ropeCost;
    public Socket[] sockets;
    public Volume[] occupancy;
    public Transform hinge, secondHinge;
    public static bool IsFloor(Kind k)=>k==Kind.Floor || k==Kind.HalfFloor || k==Kind.SmallFloor;
    public static bool Grounded(Kind k)=>IsFloor(k) || k==Kind.Fence || k==Kind.Wicket || k==Kind.ShortPost || k==Kind.Post;
    [NonSerialized] public PieceRecord record;
    public void Open(bool open){if(secondHinge)secondHinge.localRotation=Quaternion.Euler(0,open?100:0,0);if(hinge) hinge.localRotation=Quaternion.Euler(0,open?-100:0,0);}
    public void Highlight(bool active){
        var block=new MaterialPropertyBlock();
        if(active)block.SetColor("_BaseColor",new Color(1,.48f,.12f));
        foreach(var renderer in GetComponentsInChildren<Renderer>())renderer.SetPropertyBlock(active?block:null);
    }
    void OnDrawGizmosSelected(){
        if(sockets==null)return;
        Gizmos.matrix=transform.localToWorldMatrix;
        foreach(var s in sockets){
            var q=Quaternion.Euler(0,s.yaw,0);
            Gizmos.color=Color.cyan;Gizmos.DrawSphere(s.local,.055f);
            Gizmos.DrawLine(s.local-q*Vector3.right*s.halfWidth,s.local+q*Vector3.right*s.halfWidth);
            Gizmos.color=Color.yellow;Gizmos.DrawLine(s.local,s.local+q*Vector3.forward*.24f);
        }
    }
}
}

