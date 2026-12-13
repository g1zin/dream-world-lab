using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
namespace Clareira {
public class WoodHud : MonoBehaviour {
    static readonly Color ink=new Color(.075f,.105f,.09f,.95f),gold=new Color(.95f,.76f,.45f),paper=new Color(.96f,.94f,.84f);
    Font font;
    RectTransform canvas,book,bar;
    Text wood,tool,hints,reticle,stock;
    Woodsman player;
    RectTransform Rect(string n,Transform parent,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 size){
        var r=new GameObject(n,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=anchor;r.pivot=pivot;r.anchoredPosition=pos;r.sizeDelta=size;return r;
    }
    RectTransform Panel(string n,Transform parent,Vector2 a,Vector2 pivot,Vector2 pos,Vector2 size,Color c){
        var r=Rect(n,parent,a,pivot,pos,size);r.gameObject.AddComponent<Image>().color=c;return r;
    }
    Text Label(string n,Transform parent,Vector2 a,Vector2 pivot,Vector2 pos,Vector2 size,string value,int pt,Color c,TextAnchor align){
        var r=Rect(n,parent,a,pivot,pos,size);var t=r.gameObject.AddComponent<Text>();t.font=font;t.fontSize=pt;t.color=c;t.alignment=align;t.text=value;t.raycastTarget=false;return t;
    }
    public void Bind(Woodsman p){
        player=p;font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go=new GameObject("HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        go.transform.SetParent(transform,false);canvas=(RectTransform)go.transform;go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var scale=go.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1280,720);scale.matchWidthOrHeight=.5f;
        new GameObject("Eventos da clareira",typeof(EventSystem),typeof(InputSystemUIInputModule)).transform.SetParent(transform,false);
        var top=new Vector2(0,1);var middle=new Vector2(.5f,.5f);var bottom=new Vector2(.5f,0);
        var inv=Panel("Bolsa",canvas,top,top,new Vector2(26,-24),new Vector2(380,72),ink);
        Panel("Talhe",inv,top,top,Vector2.zero,new Vector2(4,72),gold);
        wood=Label("Saldo",inv,top,top,new Vector2(16,-6),new Vector2(355,34),"",24,paper,TextAnchor.MiddleLeft);
        tool=Label("Ferramenta",inv,top,top,new Vector2(17,-39),new Vector2(358,25),"",15,gold,TextAnchor.MiddleLeft);
        reticle=Label("Mira",canvas,middle,middle,Vector2.zero,new Vector2(32,32),"•",20,paper,TextAnchor.MiddleCenter);
        reticle.gameObject.AddComponent<Shadow>();
        bar=Panel("Comandos",canvas,bottom,bottom,new Vector2(0,20),new Vector2(780,60),ink);
        hints=Label("Interação",bar,middle,middle,Vector2.zero,new Vector2(770,58),"",16,paper,TextAnchor.MiddleCenter);
        book=Panel("Catálogo",canvas,middle,middle,Vector2.zero,new Vector2(820,590),ink);
        Label("Título",book,top,top,new Vector2(24,-16),new Vector2(385,48),"Carpintaria",32,paper,TextAnchor.MiddleLeft);
        stock=Label("Disponível",book,top,top,new Vector2(368,-24),new Vector2(225,32),"",17,gold,TextAnchor.MiddleRight);
        for(int i=0;i<p.world.kit.Length;i++){
            int selected=i;var item=p.world.kit[i];int col=i%5,row=i/5;
            var card=Panel(item.title,book,top,top,new Vector2(15+col*159,-78-row*77),new Vector2(154,67),new Color(.19f,.235f,.19f));
            var b=card.gameObject.AddComponent<Button>();b.targetGraphic=card.GetComponent<Image>();b.onClick.AddListener(()=>player.Select(selected));
            Label("Nome",card,top,top,new Vector2(10,-6),new Vector2(143,28),item.title,16,paper,TextAnchor.MiddleLeft);
            Label("Custo",card,top,top,new Vector2(11,-35),new Vector2(162,24),item.cost+" mad."+(item.ropeCost>0?" + "+item.ropeCost+" cordas":""),15,gold,TextAnchor.MiddleLeft);
        }
        Label("Fechar",book,top,top,new Vector2(24,-544),new Vector2(540,30),"Esc · Fechar",15,gold,TextAnchor.MiddleLeft);
        Catalog(false);
    }
    public void Catalog(bool show){if(!book)return;book.gameObject.SetActive(show);reticle.enabled=!show;bar.gameObject.SetActive(!show);stock.text=player.world.State.wood+" madeira disponível";}
    public void DrawCombat(SwordCombat combat){
        wood.fontSize=17;wood.text="Espada   ·   "+(combat.TargetMode?"Alvo fixo":"Ação livre")+"   ·   Vida "+combat.Health+"/100";
        tool.text=combat.Status;
        hints.text=combat.Hint+"\nEsq · Corte     Dir · Varredura     Espaço · Esquiva     V · Modo     1/2 · Ferramentas";
    }
    public void Draw(int amount,string context,bool mallet,int sel,string reason,bool piece){
        wood.text=amount+" madeira   "+player.world.State.fiber+" fibras   "+player.world.State.rope+" cordas";wood.fontSize=19;tool.text=(mallet?"Martelo":"Machado")+"    R · Trançar corda (3 fibras)";
        string actions=mallet?"1 · Machado     B · Catálogo":"2 · Martelo";
        if(sel<0)actions+="     3 · Espada";
        if(sel>=0)actions="Clique · Construir     Roda · Girar     Ctrl+Roda · Zoom     Shift · Livre     Esc · Cancelar";
        if(piece && mallet)actions+="     Segure direito · Desmontar";
        if(sel>=0 && context=="")context=player.world.kit[sel].title+"   ·   "+(reason==""?"Pronto para construir":reason);
        hints.text=context==""?actions:context+"\n"+actions;
    }
}
}
