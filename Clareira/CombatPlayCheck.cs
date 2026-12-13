#if UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor;

namespace Clareira {
public partial class JoineryPlayCheck {
    IEnumerator CombatTrial(){
        SetActor(new Vector3(2,.04f,-4));
        yield return KeyTap(Key.Digit3);
        var c=actor.Combat;
        Check(c.Equipped && !actor.axe.gameObject.activeSelf && !actor.hammer.gameObject.activeSelf && c.Zombies.Count==3,"espada e três zumbis");
        var shotPath=System.Environment.GetEnvironmentVariable("CLAREIRA_COMBAT_PHOTO");
        if(!string.IsNullOrEmpty(shotPath)){
            var view=actor.view;
            var rt=RenderTexture.GetTemporary(1024,576,24);
            var prev=RenderTexture.active;
            var target=view.targetTexture;
            view.targetTexture=rt;view.Render();RenderTexture.active=rt;
            var pic=new Texture2D(1024,576,TextureFormat.RGB24,false);
            pic.ReadPixels(new Rect(0,0,1024,576),0,0);pic.Apply();
            System.IO.File.WriteAllBytes(shotPath,pic.EncodeToPNG());
            view.targetTexture=target;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);Destroy(pic);
        }
        var first=c.Zombies[0];var second=c.Zombies[1];var third=c.Zombies[2];
        Vector3 origin=actor.transform.position;
        void Place(TrainingZombie z,Vector3 offset){
            z.enabled=false;
            z.GetComponent<CharacterController>().enabled=false;
            z.transform.position=origin+offset;
            Physics.SyncTransforms();
        }
        Place(first,new Vector3(-.22f,0,1.55f));Place(second,new Vector3(.29f,0,1.7f));Place(third,new Vector3(0,0,7));
        Check(!c.BeginAttack(false),"ataque alvo exige seleção");
        yield return KeyTap(Key.Tab);
        Check(c.Target==first,"Tab seleciona o primeiro alvo visível");
        yield return KeyTap(Key.Tab);
        Check(c.Target==second,"Tab alterna o alvo");
        yield return Click();yield return new WaitForSeconds(.54f);
        Check(first.Health==64 && second.Health==46,"corte atinge somente o alvo selecionado");
        Place(second,new Vector3(0,0,5));
        Check(!c.BeginAttack(false),"alcance bloqueia ataque direcionado");
        Place(second,new Vector3(.29f,0,1.7f));
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position=origin+new Vector3(0,1,.85f);wall.transform.localScale=new Vector3(2,2,.12f);
        Physics.SyncTransforms();Check(!c.BeginAttack(false),"parede bloqueia alvo");
        wall.SetActive(false);Destroy(wall);
        yield return KeyTap(Key.V);
        Check(!c.TargetMode && c.Target==null,"troca para ação limpa a seleção");
        Place(first,new Vector3(0,0,-1.4f));Place(second,new Vector3(1.45f,0,0));
        yield return Click();yield return new WaitForSeconds(.55f);
        Check(first.Health==64 && second.Health==46,"golpe livre pode errar");
        Place(first,new Vector3(-.65f,0,1.5f));Place(second,new Vector3(.65f,0,1.5f));
        InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right));yield return null;
        InputSystem.QueueStateEvent(mouse,new MouseState());yield return new WaitForSeconds(.8f);
        Check(first.Health==38 && second.Health==20 && third.Health==64 && !c.BeginAttack(true),"varredura atinge o arco e respeita recarga");
        Place(first,new Vector3(0,0,1.67f));Place(second,new Vector3(1.5f,0,0));
        yield return Click();yield return new WaitForSeconds(.47f);
        Check(first.Health==20 && second.Health==20,"corte livre acerta na frente");
        var beforeEvade=actor.transform.position;
        yield return KeyTap(Key.Space);
        c.TakeHit(12);
        yield return new WaitForSeconds(.25f);
        Check(c.Health==100 && Vector3.Distance(beforeEvade,actor.transform.position)>.45f,"esquiva desloca e evita dano");
        first.Hit(20);Check(!first.Alive,"zumbi derrotado");
        second.GetComponent<CharacterController>().enabled=true;second.enabled=true;
        Place(third,new Vector3(0,0,-6));
        SetActor(second.transform.position+Vector3.forward*1.1f);
        yield return new WaitForSeconds(2.5f);
        Check(c.Health<100,"zumbi persegue e causa dano");
        c.TakeHit(100);yield return new WaitForSeconds(2.3f);
        Check(c.Health==100 && c.Zombies.Count==3 && c.Zombies[0].Alive,"derrota reinicia o encontro");
        yield return KeyTap(Key.T);
        yield return KeyTap(Key.Digit2);
        Check(!c.Equipped && actor.hammerEquipped && !c.Zombies[0].gameObject.activeInHierarchy,"volta à carpintaria");
        yield return KeyTap(Key.Digit1);
        Check(actor.axe.gameObject.activeSelf,"machado disponível");
    }
}
}
#endif
