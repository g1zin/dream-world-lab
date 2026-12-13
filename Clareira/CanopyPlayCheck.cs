#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Clareira {
public partial class JoineryPlayCheck {
    IEnumerator CanopyTrip(){
        var tree=FindObjectsByType<CanopyTree>().OrderByDescending(t=>t.transform.position.x).First();
        var deck=world.Definition("TreeDeck");var elevator=world.Definition("Lift");
        Check(tree && deck && elevator && world.kit.Length==28,"catálogo e bosque");
        yield return KeyTap(Key.Digit2);yield return Choose(Kind.Lift);actor.Select(-1);
        var plants=FindObjectsByType<FiberReeds>();
        foreach(var reed in plants.Take(4)){
            Check(world.Gather(reed) && !world.Gather(reed),"colheita única por rebrota");
            yield return KeyTap(Key.R);yield return KeyTap(Key.R);
        }
        Check(world.State.rope==8 && world.State.fiber==0,"trançar oito cordas");
        world.State.wood=40;
        var trunk=tree.transform.position+Vector3.up*2;
        Check(Physics.Raycast(trunk+Vector3.back*2.8f,Vector3.forward,out var hit,3,Joinery.AimMask),"mira no tronco");
        var pose=actor.solver.Solve(deck,hit,0,0,false);
        Check(actor.solver.Snapped && actor.solver.Reason(deck,pose,trunk,hit.point)=="" && world.Place(deck,pose),"base presa ao tronco");
        var support=world.built.Last();
        var edge=support.transform.TransformPoint(new Vector3(0,0,1.48f));
        var e=Join(support,Kind.Lift,edge,Vector3.up);
        var bridge=Join(support,Kind.RopeBridge,support.transform.TransformPoint(Vector3.right*1.48f),Vector3.up);
        Check(world.State.rope==0 && world.Remove(bridge) && world.State.rope==2,"consumo e devolução de corda");
        yield return null;
        var lift=e.GetComponent<CanopyLift>();SetActor(lift.carriage.position+Vector3.up*.04f);
        yield return new WaitForSeconds(.2f);world.Door(e);
        yield return new WaitForSeconds(4);
        Check(Mathf.Abs(actor.transform.position.y-5)<.14f && !lift.Moving,"subida com passageiro");
        world.Door(e);yield return new WaitForSeconds(4);
        Check(Mathf.Abs(actor.transform.position.y-.18f)<.14f && !lift.Moving,"descida com passageiro");
        world.Door(e);SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        yield return null;yield return null;
        var loaded=FindAnyObjectByType<Settlement>();
        var restored=loaded.built.First(p=>p.kind==Kind.Lift).GetComponent<CanopyLift>();
        Check(loaded.State.rope==2 && loaded.State.reeds.Count==4 && restored.carriage.localPosition.y==0,"recarga dos recursos e do elevador");
    }
}
}
#endif