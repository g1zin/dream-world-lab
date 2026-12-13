using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace DW.Treino
{
    public sealed class KimonoImportado : MonoBehaviour
    {
        Mesh roupa, peleRecortada;
        Material tecido, porcelana;

        static Vector3 Vetor(BinaryReader r) => new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());

        static Matrix4x4 Base(Vector3 pelvis, Vector3 direita, Vector3 esquerda, Vector3 pe)
        {
            var m = Matrix4x4.identity;
            m.SetColumn(0, direita-esquerda);
            m.SetColumn(1, (direita+esquerda)*.5f-pelvis);
            m.SetColumn(2, pe-pelvis);
            m.SetColumn(3, new Vector4(pelvis.x,pelvis.y,pelvis.z,1));
            return m;
        }

        public static void Vestir(Animator ator, Material modelo)
        {
            var corpo=ator.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.name.Contains("Body"));
            var go=new GameObject("Quimono floral");
            go.transform.SetParent(corpo.transform,false);
            go.AddComponent<KimonoImportado>().Montar(corpo,modelo);
            foreach(var r in corpo.GetComponentsInChildren<SkinnedMeshRenderer>())
                if(r.name=="Traje de viagem") r.enabled=false;
        }

        void Montar(SkinnedMeshRenderer corpo, Material modelo)
        {
            var ossos=corpo.bones;
            var nomes=ossos.Select(b=>b.name).ToArray();
            roupa=LerMalha(corpo,"TrajeElfa/DWKimono","Quimono floral",true,out var matriz);
            peleRecortada=LerMalha(corpo,"TrajeElfa/DWManequim","Manequim CLO",false,out _);
            foreach(var anterior in corpo.GetComponentInParent<Animator>().GetComponentsInChildren<SkinnedMeshRenderer>())
                anterior.enabled=false;
            var avatar=new GameObject("Manequim do kit").AddComponent<SkinnedMeshRenderer>();
            avatar.transform.SetParent(transform,false);
            avatar.sharedMesh=peleRecortada;avatar.bones=ossos;avatar.rootBone=corpo.rootBone;avatar.localBounds=corpo.localBounds;
            porcelana=new Material(modelo){name="Manequim fosco"};
            porcelana.SetColor("_BaseColor",new Color(.68f,.59f,.51f));porcelana.SetFloat("_Smoothness",.18f);
            avatar.sharedMaterial=porcelana;
            tecido=new Material(modelo){name="Brocado marfim e dourado"};
            tecido.SetColor("_BaseColor",Color.white);tecido.SetTexture("_BaseMap",Resources.Load<Texture2D>("TrajeElfa/Brocado"));
            tecido.SetFloat("_Smoothness",.28f);tecido.SetFloat("_Cull",0);
            var render=gameObject.AddComponent<SkinnedMeshRenderer>();
            render.sharedMesh=roupa;render.bones=ossos;render.rootBone=corpo.rootBone;render.sharedMaterial=tecido;render.localBounds=corpo.localBounds;
            ConfigurarTecido(render,ossos,nomes,matriz);
        }

        static Mesh LerMalha(SkinnedMeshRenderer corpo,string recurso,string nomeMalha,bool comUV,out Matrix4x4 matriz)
        {
            using var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>(recurso).bytes));
            var ossos=corpo.bones;
            var nomes=ossos.Select(b=>b.name).ToArray();
            var bind=corpo.sharedMesh.bindposes;
            var indices=new int[r.ReadInt32()];
            for(int i=0;i<indices.Length;i++)
                indices[i]=Array.IndexOf(nomes,Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())));
            Vector3 Origem(string nome)=>bind[Array.IndexOf(nomes,nome)].inverse.MultiplyPoint3x4(Vector3.zero);
            var origem=Base(Vetor(r),Vetor(r),Vetor(r),Vetor(r));
            var destino=Base(Origem("pelvis"),Origem("upperarm_r"),Origem("upperarm_l"),Origem("ball_r"));
            matriz=destino*origem.inverse;
            var normal=matriz.inverse.transpose;
            int count=r.ReadInt32();
            var pontos=new Vector3[count]; var normais=new Vector3[count]; var uv=new Vector2[count];var pesos=new BoneWeight[count];
            for(int i=0;i<count;i++){
                pontos[i]=matriz.MultiplyPoint3x4(Vetor(r));
                normais[i]=normal.MultiplyVector(Vetor(r)).normalized;
                uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                int Bone(){int b=indices[r.ReadInt32()];return Mathf.Max(0,b);}
                pesos[i]=new BoneWeight{boneIndex0=Bone(),weight0=r.ReadSingle(),boneIndex1=Bone(),weight1=r.ReadSingle(),
                    boneIndex2=Bone(),weight2=r.ReadSingle(),boneIndex3=Bone(),weight3=r.ReadSingle()};
            }
            var tris=new int[r.ReadInt32()];
            for(int i=0;i<tris.Length;i++)tris[i]=r.ReadInt32();
            if(matriz.determinant>0)for(int i=0;i<tris.Length;i+=3)(tris[i+1],tris[i+2])=(tris[i+2],tris[i+1]);
            var roupa=new Mesh{name=nomeMalha,indexFormat=IndexFormat.UInt32};
            roupa.vertices=pontos;roupa.normals=normais;roupa.uv=uv;roupa.triangles=tris;roupa.boneWeights=pesos;roupa.bindposes=bind;
            roupa.RecalculateBounds();if(comUV)roupa.RecalculateTangents();
            return roupa;
        }
        // Each side has a mid-skirt and a hem spring. Their displacements overlap
        // smoothly across the brocade and are applied before the original skinning.
        sealed class Guia {
            public Transform osso;
            public Vector3 local, anterior, deslocamento, velocidade;

            public int canal;
            public float alcance;
        }
        Guia[] guias;
        SkinnedMeshRenderer visual;
        bool iniciado;
        public float MovimentoMaximo { get; private set; }
        public void ReporFisica(){iniciado=false;}

        void ConfigurarTecido(SkinnedMeshRenderer render, Transform[] ossos,string[] nomes,Matrix4x4 molde)
        {
            visual=render;
            var vertices=roupa.vertices;
            var paraMolde=molde.inverse;
            var baseMolde=vertices.Select(v=>paraMolde.MultiplyPoint3x4(v)).ToArray();
            guias=new Guia[4];
            for(int k=0;k<4;k++){
                int lado=k/2; bool barra=k%2==1;
                int indice=Array.IndexOf(nomes,(barra?"calf_":"thigh_")+(lado==0?"l":"r"));
                var bind=roupa.bindposes[indice];
                var referencia=new Vector3(lado==0?-.095f:.095f,-.038f,barra?.12f:.61f);
                var osso=ossos[indice];
                // Convert model-space displacements to skin bind space using the full
                // calibrated matrix, including its handedness and FBX scale.
                guias[k]=new Guia{osso=osso,local=bind.MultiplyPoint3x4(molde.MultiplyPoint3x4(referencia)),
                    canal=roupa.blendShapeCount,alcance=barra?.087f:.040f};
                for(int eixo=0;eixo<3;eixo++){
                    var dir=eixo==0?Vector3.right:eixo==1?Vector3.up:Vector3.forward;
                    var delta=new Vector3[vertices.Length];
                    for(int i=0;i<delta.Length;i++){
                        var p=baseMolde[i];
                        float parteDireita=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.065f,.065f,p.x));
                        float saia=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,.99f,p.z));
                        float bainha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.64f,p.z));
                        float influencia=saia*(barra?bainha:1-bainha)*(lado==0?1-parteDireita:parteDireita);
                        delta[i]=bind.inverse.MultiplyVector(dir)*influencia;
                    }
                    roupa.AddBlendShapeFrame("Tecido "+k+" "+eixo,100,delta,null,null);
                }
            }
        }

        void LateUpdate()
        {
            if(guias==null)return;
            float dt=Time.deltaTime;
            foreach(var g in guias){
                var ancora=g.osso.TransformPoint(g.local);
                var passo=ancora-g.anterior;
                if(!iniciado || dt<=0 || dt>.16f || passo.sqrMagnitude>.25f){
                    g.deslocamento=g.velocidade=Vector3.zero;
                }else{
                    g.deslocamento=Vector3.ClampMagnitude(g.deslocamento-passo*.70f,g.alcance);
                    int n=Mathf.Clamp(Mathf.CeilToInt(dt*120),1,20);
                    float h=dt/n;
                    for(int j=0;j<n;j++){
                        g.velocidade+=(-95*g.deslocamento-11*g.velocidade)*h;
                        g.deslocamento=Vector3.ClampMagnitude(g.deslocamento+g.velocidade*h,g.alcance);
                    }
                }
                g.anterior=ancora;
                MovimentoMaximo=Mathf.Max(MovimentoMaximo,g.deslocamento.magnitude);
                var local=g.osso.InverseTransformVector(g.deslocamento);
                for(int eixo=0;eixo<3;eixo++)visual.SetBlendShapeWeight(g.canal+eixo,local[eixo]*100);
            }
            iniciado=true;
        }
        void OnDestroy(){if(peleRecortada)Destroy(peleRecortada);if(roupa)Destroy(roupa);if(tecido)Destroy(tecido);if(porcelana)Destroy(porcelana);}
    }
}
