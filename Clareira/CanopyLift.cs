using UnityEngine;
namespace Clareira {
[DefaultExecutionOrder(-20)]
public sealed class CanopyLift:MonoBehaviour {
    public Transform carriage,cable;
    TimberPiece piece;
    CharacterController rider;
    const float Bottom=-4.82f;
    float Target=>piece.record.open?0f:Bottom;
    public bool Moving=>piece && piece.record!=null && Mathf.Abs(carriage.localPosition.y-Target)>.002f;
    void Start(){
        piece=GetComponent<TimberPiece>();
        if(piece.record==null){enabled=false;return;}
        rider=FindAnyObjectByType<Woodsman>()?.GetComponent<CharacterController>();
        Position(Target);
    }
    void Position(float height){
        carriage.localPosition=Vector3.up*height;
        float length=2.65f-height;
        cable.localPosition=new Vector3(.84f,2.65f-length*.5f,0);
        cable.localScale=new Vector3(.045f,length*.5f,.045f);
    }
    void Update(){
        if(!Moving)return;
        float y=carriage.localPosition.y;
        float next=Mathf.MoveTowards(y,Target,Time.deltaTime*1.6f);
        float dy=next-y;
        bool aboard=false;
        if(rider && rider.enabled){
            var feet=carriage.InverseTransformPoint(rider.transform.position);
            aboard=Mathf.Abs(feet.x)<1.08f && Mathf.Abs(feet.z)<1.08f && feet.y>=-.09f && feet.y<.24f;
        }
        if(aboard && dy>0)rider.Move(Vector3.up*dy);
        Position(next);Physics.SyncTransforms();
        if(aboard && dy<0)rider.Move(Vector3.up*dy);
    }
}
}