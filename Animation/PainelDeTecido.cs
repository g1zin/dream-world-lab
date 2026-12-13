using System.Collections.Generic;
using UnityEngine;

namespace DW.Treino
{
    // Simulate the displacement of cloth relative to the *current* skinned pose.
    // LateUpdate keeps anchors on the animated knee and ankle between physics ticks.
    [DefaultExecutionOrder(200)]
    public sealed class PainelDeTecido : MonoBehaviour
    {
        struct Costura { public int a,b; public float fator; }
        Mesh mesh;
        Vector3[] baseLocal, anterior, ancora, pontos, velocidade, deslocamento, saida;
        Matrix4x4[] bind, matrizes;
        Transform[] ossos;
        BoneWeight[] pesos;
        float[] limite;
        Costura[] costuras; float[] distancias;
        public float DesvioMaximo { get; private set; }
        CapsuleCollider[] corpo;
        struct Capsula { public Vector3 a,eixo; public float comprimento2,raio; }
        Capsula[] contatos;
        bool iniciou;
        public void Preparar(Mesh m,Transform[] bones,float[] limites,CapsuleCollider[] caps)
        {
            mesh=m;baseLocal=m.vertices;ossos=bones;bind=m.bindposes;pesos=m.boneWeights;limite=limites;corpo=caps;
            contatos=new Capsula[caps.Length];matrizes=new Matrix4x4[bones.Length];
            int n=limite.Length;
            anterior=new Vector3[n];ancora=new Vector3[n];pontos=new Vector3[n];velocidade=new Vector3[n];deslocamento=new Vector3[n];saida=new Vector3[n];
            var lista=new List<Costura>();var vistos=new HashSet<ulong>();
            void Ligar(int a,int b,float fator)
            {
                int i=Mathf.Min(a,b),j=Mathf.Max(a,b);ulong chave=((ulong)(uint)i<<32)|(uint)j;
                if(vistos.Add(chave))lista.Add(new Costura{a=i,b=j,fator=fator});
            }
            var tri=m.triangles;
            for(int i=0;i<tri.Length;i+=3){Ligar(tri[i],tri[i+1],.83f);Ligar(tri[i+1],tri[i+2],.83f);Ligar(tri[i+2],tri[i],.83f);}
            costuras=lista.ToArray();distancias=new float[costuras.Length];mesh.MarkDynamic();
            // Render the evaluated cloth directly, with no additional skinning pass.
            m.bindposes=System.Array.Empty<Matrix4x4>();
        }
        public void Repor(){iniciou=false;}
        void LateUpdate()
        {
            for(int i=0;i<ossos.Length;i++)if(ossos[i])matrizes[i]=ossos[i].localToWorldMatrix*bind[i];
            for(int i=0;i<limite.Length;i++){
                var w=pesos[i];var p=baseLocal[i];
                ancora[i]=matrizes[w.boneIndex0].MultiplyPoint3x4(p)*w.weight0+matrizes[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1;
            }
            for(int j=0;j<corpo.Length;j++){
                var c=corpo[j];var t=c.transform;var half=t.up*Mathf.Max(0,c.height*.5f-c.radius);
                var center=t.TransformPoint(c.center);var eixo=2*half;
                contatos[j]=new Capsula{a=center-half,eixo=eixo,comprimento2=Mathf.Max(eixo.sqrMagnitude,.000001f),raio=c.radius+.002f};
            }
            float dt=Mathf.Min(Time.deltaTime,.045f);
            bool reset=!iniciou||dt<=.0001f||(ancora[0]-anterior[0]).sqrMagnitude>.16f;
            int steps=Mathf.Clamp(Mathf.CeilToInt(dt*100),1,5);
            float h=dt/steps;
            for(int i=0;i<limite.Length;i++){
                if(reset){deslocamento[i]=velocidade[i]=Vector3.zero;}
                else deslocamento[i]=Vector3.ClampMagnitude(deslocamento[i]-.18f*(ancora[i]-anterior[i]),limite[i]);
            }
            for(int j=0;j<costuras.Length;j++){var e=costuras[j];distancias[j]=(ancora[e.a]-ancora[e.b]).magnitude;}
            for(int sub=0;sub<steps&&!reset;sub++){
                for(int i=0;i<limite.Length;i++){
                    pontos[i]=ancora[i];
                    if(limite[i]==0)continue;
                    velocidade[i]+=(Physics.gravity*.82f-deslocamento[i]*80f)*h;
                    velocidade[i]*=Mathf.Exp(-8*h);pontos[i]+=deslocamento[i]+velocidade[i]*h;
                }
                for(int iter=0;iter<3;iter++){
                    for(int j=0;j<costuras.Length;j++){var e=costuras[j];
                        float wa=limite[e.a],wb=limite[e.b];if(wa+wb==0)continue;
                        Vector3 d=pontos[e.b]-pontos[e.a];float len=d.magnitude;
                        if(len<.00001f)continue;
                        float rest=distancias[j];
                        var corr=d*((len-rest)/len*e.fator/(wa+wb));
                        pontos[e.a]+=wa*corr;pontos[e.b]-=wb*corr;
                    }
                    for(int i=0;i<limite.Length;i++){
                        if(limite[i]==0)continue;
                        foreach(var c in contatos){
                            var centro=c.a+c.eixo*Mathf.Clamp01(Vector3.Dot(pontos[i]-c.a,c.eixo)/c.comprimento2);
                            var d=pontos[i]-centro;float r2=d.sqrMagnitude;
                            if(r2<c.raio*c.raio && r2>.0000001f)pontos[i]=centro+d*(c.raio/Mathf.Sqrt(r2));
                        }
                        pontos[i]=ancora[i]+Vector3.ClampMagnitude(pontos[i]-ancora[i],limite[i]);
                    }
                }
                for(int i=0;i<limite.Length;i++){
                    var novo=pontos[i]-ancora[i];velocidade[i]=Vector3.ClampMagnitude((novo-deslocamento[i])/h,1.6f);deslocamento[i]=novo;
                }
            }
            var inv=transform.worldToLocalMatrix;float max2=0;
            for(int i=0;i<limite.Length;i++){saida[i]=inv.MultiplyPoint3x4(ancora[i]+deslocamento[i]);anterior[i]=ancora[i];max2=Mathf.Max(max2,deslocamento[i].sqrMagnitude);}
            DesvioMaximo=Mathf.Sqrt(max2);
            mesh.vertices=saida;mesh.RecalculateNormals();mesh.RecalculateBounds();iniciou=true;
        }
    }
}

