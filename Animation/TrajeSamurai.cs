using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using H = UnityEngine.HumanBodyBones;

namespace DW.Treino
{
    // All geometry is authored in the traveler's bind pose and uses her original bind matrices.
    public sealed class TrajeSamurai : MonoBehaviour
    {
        readonly List<Vector3> vertices = new();
        readonly List<BoneWeight> pesos = new();
        readonly List<int>[] faces = {new(),new(),new(),new(),new()};
        readonly Dictionary<H,int> indice = new();
        SkinnedMeshRenderer pele;
        Mesh malha, peleCoberta, peleOriginal;
        readonly List<float> folga = new();
        readonly List<Mesh> paineis = new();
        readonly List<GameObject> objetosFisicos = new();
        readonly List<PainelDeTecido> tecidos = new();
        Transform referencial;
        CapsuleCollider[] pernas;
        Material[] materiais;
        Vector3 centro, direita, cima, frente;
        float unidade, metadeOmbros, alturaGola;
        const int Linho=0, Dobra=1, Gola=2, Grafite=3, Vivo=4;
        const int Lados=48;

        public static void Vestir(Animator ator, Material baseMaterial)
        {
            var pele=ator.GetComponentsInChildren<SkinnedMeshRenderer>().First(x=>x.name.Contains("Body"));
            foreach(var roupa in pele.GetComponentsInChildren<SkinnedMeshRenderer>())
                if(roupa.name=="Traje de viagem")roupa.enabled=false;
            var raiz=new GameObject("Traje samurai • linho branco");
            raiz.transform.SetParent(pele.transform,false);
            raiz.AddComponent<TrajeSamurai>().Montar(ator,pele,baseMaterial);
        }
        void Montar(Animator ator, SkinnedMeshRenderer corpo, Material baseMaterial)
        {
            pele=corpo;
            foreach(H h in new[]{H.Hips,H.Spine,H.Chest,H.Neck,H.LeftUpperArm,H.RightUpperArm,H.LeftUpperLeg,H.RightUpperLeg,H.LeftLowerLeg,H.RightLowerLeg,H.LeftFoot,H.RightFoot,H.LeftToes,H.RightToes})
            {
                var osso=ator.GetBoneTransform(h);
                if(osso)indice[h]=System.Array.IndexOf(pele.bones,osso);
            }
            centro=Osso(H.Hips);
            direita=(Osso(H.RightUpperLeg)-Osso(H.LeftUpperLeg)).normalized;
            cima=Vector3.ProjectOnPlane(Osso(H.Neck)-centro,direita).normalized;
            frente=Vector3.Cross(direita,cima).normalized;
            if(indice.ContainsKey(H.LeftToes) && Vector3.Dot(Osso(H.LeftToes)-Osso(H.LeftFoot),frente)<0)frente=-frente;
            unidade=Vector3.Dot(Osso(H.Neck)-Osso(H.LeftFoot),cima)/1.46f;
            metadeOmbros=Mathf.Abs(P(H.RightUpperArm).x-P(H.LeftUpperArm).x)*.5f;
            alturaGola=P(H.Neck).y+.028f;
            materiais=new Material[5];
            string[] nomes={"Linho marfim","Pregas frias","Lapela branca","Faixa de algodão","Bordado grafite"};
            Color[] cores={new(.76f,.785f,.84f),new(.59f,.63f,.72f),new(.89f,.89f,.87f),new(.04f,.043f,.065f),new(.145f,.155f,.20f)};
            for(int i=0;i<5;i++){var m=new Material(baseMaterial){name=nomes[i]};m.SetColor("_BaseColor",cores[i]);m.SetFloat("_Smoothness",.16f);m.doubleSidedGI=true;m.SetFloat("_Cull",0);materiais[i]=m;}
            referencial=ator.transform.parent;
            pernas=new[]{Capsula(ator,H.LeftUpperLeg,H.LeftLowerLeg,.075f),Capsula(ator,H.RightUpperLeg,H.RightLowerLeg,.075f),Capsula(ator,H.LeftLowerLeg,H.LeftFoot,.048f),Capsula(ator,H.RightLowerLeg,H.RightFoot,.048f)};
            Perna(true);Perna(false);Casaco(); OcultarPeleSobCalcas();
            malha=new Mesh{name="Traje cruzado • pele e pregas"};
            malha.SetVertices(vertices);malha.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++)malha.SetTriangles(faces[i],i);
            malha.boneWeights=pesos.ToArray();malha.bindposes=pele.sharedMesh.bindposes;malha.RecalculateNormals();malha.RecalculateBounds();
            var r=gameObject.AddComponent<SkinnedMeshRenderer>();r.sharedMesh=malha;r.bones=pele.bones;r.rootBone=pele.rootBone;r.localBounds=pele.localBounds;r.sharedMaterials=materiais;
        }
        Vector3 Osso(H h)=>pele.sharedMesh.bindposes[indice[h]].inverse.MultiplyPoint3x4(Vector3.zero);
        Vector3 P(H h){var d=(Osso(h)-centro)/unidade;return new Vector3(Vector3.Dot(d,direita),Vector3.Dot(d,cima),Vector3.Dot(d,frente));}
        int V(Vector3 p,H a,H b,float mistura)
        {
            vertices.Add(centro+unidade*(p.x*direita+p.y*cima+p.z*frente));
            folga.Add(0);
            pesos.Add(new BoneWeight{boneIndex0=indice[a],weight0=1-mistura,boneIndex1=indice[b],weight1=mistura});return vertices.Count-1;
        }
        void Quad(int a,int b,int c,int d,int m)
        {
            var f=faces[m];f.Add(a);f.Add(b);f.Add(c);f.Add(a);f.Add(c);f.Add(d);
        }
        void Anel(int inicio,int j,int m)
        {
            int n=(j+1)%Lados;
            Quad(inicio-Lados+j,inicio-Lados+n,inicio+n,inicio+j,m);
        }
        void Perna(bool esquerda)
        {
            H coxa=esquerda?H.LeftUpperLeg:H.RightUpperLeg, canela=esquerda?H.LeftLowerLeg:H.RightLowerLeg, pe=esquerda?H.LeftFoot:H.RightFoot;
            Vector3 h=P(coxa),k=P(canela),f=P(pe);
            float[] alturas={f.y+.04f,f.y+.058f,f.y+.083f,f.y+.121f,f.y+.17f,Mathf.Lerp(f.y,k.y,.63f),k.y,Mathf.Lerp(k.y,h.y,.48f),h.y-.045f,.03f,.095f};
            float[] larg={.053f,.061f,.108f,.134f,.137f,.139f,.137f,.139f,.135f,.121f,.106f};
            float[] prof={.061f,.073f,.106f,.128f,.132f,.130f,.131f,.144f,.155f,.151f,.143f};
            float[] limites={0,.002f,.010f,.023f,.033f,.038f,.031f,.033f,.022f,.004f,0};
            int inicioPainel=vertices.Count;
            for(int i=0;i<alturas.Length;i++)
            {
                float y=alturas[i];bool baixo=y<k.y;
                var p=baixo?Vector3.Lerp(f,k,Mathf.InverseLerp(f.y,k.y,y)):Vector3.Lerp(k,h,Mathf.InverseLerp(k.y,h.y,y));
                H a=canela,b=coxa;float peso=Mathf.SmoothStep(0,1,Mathf.InverseLerp(k.y-.085f,k.y+.11f,y));
                if(y>k.y+.11f){a=coxa;b=H.Hips;peso=Mathf.SmoothStep(0,1,Mathf.InverseLerp(h.y-.12f,.09f,y));}
                int inicio=vertices.Count;
                for(int j=0;j<Lados;j++){
                    float ang=2*Mathf.PI*j/Lados, onda=Mathf.Cos(3*ang+(esquerda?.42f:1f)+.19f*i);
                    float prega=(.003f+.009f*Mathf.Sin(Mathf.PI*i/10))*onda + .004f*Mathf.Cos(5*ang-.27f*i);
                    float lado=Mathf.Sin(ang),z=Mathf.Cos(ang);
                    float fora=esquerda?-1:1;
                    float x=p.x+fora*.010f+lado*(larg[i]+prega);
                    if(i<8 && x*fora<.006f)x=fora*(.006f+.08f*Mathf.Abs(x));
                    V(new Vector3(x,y+((i>=2 && i<=5)?.021f*Mathf.Sin(2*ang+.62f*i+(esquerda?.3f:.9f)):0),p.z+z*(prof[i]+prega)),a,b,peso);
                    folga[folga.Count-1]=limites[i];
                    if(i>0)Anel(inicio,j,Linho);
                }
            }
            SepararPainel(esquerda?"Tecido da perna esquerda":"Tecido da perna direita",inicioPainel,pernas);
            // Close the gathering above the ankle, then add dark gaiters and crossed sandal straps.
            for(int i=0;i<4;i++){
                float y=f.y-.015f+i*.023f;int inicio=vertices.Count;
                for(int j=0;j<Lados;j++){float a=2*Mathf.PI*j/Lados;V(new Vector3(f.x+.052f*Mathf.Sin(a),y,f.z+.059f*Mathf.Cos(a)),canela,pe,.42f);if(i>0)Anel(inicio,j,i==2?Vivo:Grafite);}
            }
            Vector3 toe=indice.ContainsKey(esquerda?H.LeftToes:H.RightToes)?P(esquerda?H.LeftToes:H.RightToes):f+new Vector3(0,-.065f,.14f);
            float solo=Mathf.Min(f.y-.058f,toe.y-.029f);
            for(int i=0;i<4;i++){
                int inicio=vertices.Count;float[] yy={0,.012f,.027f,.035f};
                for(int j=0;j<Lados;j++){float a=2*Mathf.PI*j/Lados;V(new Vector3(f.x+.057f*Mathf.Sin(a),solo+yy[i],Mathf.Lerp(f.z-.066f,toe.z+.067f,(1+Mathf.Cos(a))*.5f)),pe,pe,0);if(i>0)Anel(inicio,j,i==2?Vivo:Grafite);}
            }
            for(int dir=-1;dir<=1;dir+=2){
                int start=vertices.Count;
                for(int q=0;q<=12;q++){
                    float t=q/12f,x=(t-.5f)*.105f*dir;
                    float y=solo+.036f+.045f*Mathf.Sin(Mathf.PI*t);
                    float z=Mathf.Lerp(f.z+.018f,toe.z+.02f,t);
                    V(new Vector3(f.x+x,y,z-.008f),pe,pe,0);V(new Vector3(f.x+x,y,z+.008f),pe,pe,0);
                    if(q>0)Quad(start+q*2-2,start+q*2,start+q*2+1,start+q*2-1,Grafite);
                }
            }
        }
        Vector3 Torso(float u,float a,float extra=0)
        {
            float[] xs={.191f,.174f,.168f,.201f,Mathf.Max(.20f,metadeOmbros+.02f),.087f};
            float[] zs={.153f,.139f,.133f,.155f,.133f,.082f};
            float[] ys={.018f,.074f,.139f,alturaGola*.61f,alturaGola*.86f,alturaGola};
            float t=Mathf.Clamp01(u)*5;int i=Mathf.Min(4,(int)t);float k=t-i;
            float y=Mathf.Lerp(ys[i],ys[i+1],k);
            var centroPeito=P(indice.ContainsKey(H.Chest)?H.Chest:H.Spine);
            return new Vector3((Mathf.Lerp(xs[i],xs[i+1],k)+extra)*Mathf.Sin(a),y,Mathf.Lerp(0,centroPeito.z,u)+(.014f+Mathf.Lerp(zs[i],zs[i+1],k)+extra)*Mathf.Cos(a));
        }
        int VT(Vector3 p){
            H chest=indice.ContainsKey(H.Chest)?H.Chest:H.Spine;
            if(p.y<.22f)return V(p,H.Hips,H.Spine,Mathf.InverseLerp(.07f,.22f,p.y));
            return V(p,H.Spine,chest,Mathf.InverseLerp(.22f,alturaGola*.75f,p.y));
        }
        void Casaco()
        {
            var source = pele.sharedMesh;
            var points = source.vertices;
            var skin = source.boneWeights;
            var triangles = source.triangles;
            for (int v = 0; v < points.Length; v++)
            {
                var delta = (points[v] - centro) / unidade;
                points[v] = new Vector3(Vector3.Dot(delta,direita), Vector3.Dot(delta,cima), Vector3.Dot(delta,frente));
            }
            const int rows = 40, columns = 64;
            float shoulderY = P(H.RightUpperArm).y;

            for (int row = 0; row <= rows; row++)
            {
                float t = row / (float)rows;
                // Moving the seam across the chest keeps both lapel edges continuous.
                float seam = Mathf.Lerp(-.95f, .71f, t);
                for (int col = 0; col <= columns; col++)
                {
                    float angle = seam + 2*Mathf.PI*col/columns;
                    float x = Mathf.Sin(angle), z = Mathf.Cos(angle);
                    float side = Mathf.Pow(Mathf.Abs(x), 12);
                    float shoulder = Mathf.Exp(-Mathf.Pow((x-.72f)/.41f,2));
                    float neck = shoulderY + .027f + .081f*shoulder - .052f*Mathf.Pow(Mathf.Max(0,z),5);
                    float y = Mathf.Lerp(.048f, neck - .103f*side, t);
                    var axis = new Vector2(0, Mathf.Lerp(0,P(H.Neck).z,t));
                    var ray = new Vector2(x,z);
                    float radius = float.PositiveInfinity;
                    int nearest = -1;
                    // Intersect the horizontal pattern line with the actual bind-pose body.
                    for (int k = 0; k < triangles.Length; k += 3)
                    {
                        var a = points[triangles[k]]; var b = points[triangles[k+1]]; var c = points[triangles[k+2]];
                        if ((a.y<y && b.y<y && c.y<y)||(a.y>=y && b.y>=y && c.y>=y)) continue;
                        if ((a.y<y)==(b.y<y)) { var swap=a; a=c; c=swap; }
                        else if ((a.y<y)==(c.y<y)) { var swap=a; a=b; b=swap; }
                        var p = Vector3.Lerp(a,b,(y-a.y)/(b.y-a.y));
                        var q = Vector3.Lerp(a,c,(y-a.y)/(c.y-a.y));
                        var line = new Vector2(q.x-p.x,q.z-p.z);
                        float det = ray.x*line.y-ray.y*line.x;
                        if (Mathf.Abs(det)<1e-8f) continue;
                        var start = new Vector2(p.x,p.z)-axis;
                        float dist=(start.x*line.y-start.y*line.x)/det;
                        float u=(start.x*ray.y-start.y*ray.x)/det;
                        if (u<0 || u>1 || dist<.035f || dist>=radius) continue;
                        radius=dist;
                        var hit=new Vector3(axis.x+x*dist,y,axis.y+z*dist);
                        float best=float.PositiveInfinity;
                        for(int h=0;h<3;h++){int id=triangles[k+h];float d=(points[id]-hit).sqrMagnitude;if(d<best){best=d;nearest=id;}}
                    }
                    float contour = 1 / Mathf.Sqrt(x*x/(.148f*.148f) + z*z/(.114f*.114f));
                    if(nearest<0) radius=contour;
                    radius=Mathf.Min(radius,contour + (z>0?.054f:.027f));
                    float edge = Mathf.Min(col,columns-col);
                    float fold = .008f*Mathf.Pow(.5f+.5f*Mathf.Cos(32*t+3*x+2*z),3)*Mathf.Sin(Mathf.PI*t);
                    float ease = .007f + fold + .003f*Mathf.Exp(-edge*edge*.45f);
                    var pos=new Vector3(axis.x+x*(radius+ease),y,axis.y+z*(radius+ease));
                    // Ease the tucked hem out to meet the existing obi.
                    var belt=Torso(Mathf.Lerp(.14f,.36f,Mathf.InverseLerp(.048f,.116f,y)),angle);
                    float tuck=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.108f,.19f,y));
                    pos.x=Mathf.Lerp(pos.x,belt.x,tuck);pos.z=Mathf.Lerp(pos.z,belt.z,tuck);
                    int v=VT(pos);
                    if(nearest>=0 && y>shoulderY-.045f && Mathf.Abs(x)>.45f && radius<contour+.024f) pesos[v]=skin[nearest];
                    if(row>0 && col>0)
                        Quad(v-columns-2,v-columns-1,v,v-1,col<=3?Gola:Linho);
                }
            }
            for(int i=0;i<5;i++){
                float u=Mathf.Lerp(.14f,.36f,i/4f);int ini=vertices.Count;
                for(int j=0;j<Lados;j++){VT(Torso(u,j*2*Mathf.PI/Lados,.012f));if(i>0)Anel(ini,j,i==2?Vivo:Grafite);}
            }
            for(int k=0;k<2;k++){
                int ini=vertices.Count;
                for(int i=0;i<=8;i++){
                    float t=i/8f;float a=.14f+(k==0?.45f:-.2f)*t;
                    for(int j=0;j<2;j++){
                        var p=Torso(.32f,a+(j-.5f)*.19f,.018f+.018f*t);p.y-=t*(k==0?.105f:.075f);VT(p);folga[folga.Count-1]=.016f*t*t;
                    }
                    if(i>0){int a0=ini+(i-1)*2;Quad(a0,a0+1,a0+3,a0+2,Grafite);}
                }
                SepararPainel("Ponta da faixa "+(k+1),ini,System.Array.Empty<CapsuleCollider>());
            }
        }
        void OcultarPeleSobCalcas()
        {
            peleOriginal=pele.sharedMesh;peleCoberta=Instantiate(peleOriginal);
            var pontos=peleOriginal.vertices;var ws=peleOriginal.boneWeights;
            var perna=new HashSet<int>{indice[H.LeftUpperLeg],indice[H.RightUpperLeg],indice[H.LeftLowerLeg],indice[H.RightLowerLeg]};
            float barra=Mathf.Max(P(H.LeftFoot).y,P(H.RightFoot).y)+.064f;
            var coberto=new bool[pontos.Length];
            for(int i=0;i<pontos.Length;i++){
                float y=Vector3.Dot(pontos[i]-centro,cima)/unidade;
                var w=ws[i];float peso=(perna.Contains(w.boneIndex0)?w.weight0:0)+(perna.Contains(w.boneIndex1)?w.weight1:0)
                    +(perna.Contains(w.boneIndex2)?w.weight2:0)+(perna.Contains(w.boneIndex3)?w.weight3:0);
                coberto[i]=y>barra && y<.045f && peso>.58f;
            }
            for(int slot=0;slot<peleOriginal.subMeshCount;slot++){
                var tris=peleOriginal.GetTriangles(slot);var manter=new List<int>(tris.Length);
                for(int i=0;i<tris.Length;i+=3){
                    if(coberto[tris[i]] && coberto[tris[i+1]] && coberto[tris[i+2]])continue;
                    manter.Add(tris[i]);manter.Add(tris[i+1]);manter.Add(tris[i+2]);
                }
                peleCoberta.SetTriangles(manter,slot,false);
            }
            peleCoberta.name="Corpo sob o traje";pele.sharedMesh=peleCoberta;
        }
        CapsuleCollider Capsula(Animator ator,H proximal,H distal,float raio)
        {
            var a=ator.GetBoneTransform(proximal);var b=ator.GetBoneTransform(distal);
            var go=new GameObject("Contato de tecido "+proximal);
            go.layer=2;
            go.transform.SetParent(a,false);
            go.transform.position=(a.position+b.position)*.5f;
            go.transform.rotation=Quaternion.FromToRotation(Vector3.up,b.position-a.position);
            var escala=go.transform.lossyScale;
            go.transform.localScale=new Vector3(1/Mathf.Abs(escala.x),1/Mathf.Abs(escala.y),1/Mathf.Abs(escala.z));
            var c=go.AddComponent<CapsuleCollider>();c.isTrigger=true;c.radius=raio;
            c.height=Vector3.Distance(a.position,b.position)+raio*.28f;
            objetosFisicos.Add(go);return c;
        }

        // Use metre-scale renderer space, independent of the FBX armature's import scale.
        void SepararPainel(string nome,int primeiro,CapsuleCollider[] colisores)
        {
            int count=vertices.Count-primeiro;
            var go=new GameObject(nome);go.transform.SetParent(referencial,false);objetosFisicos.Add(go);
            var matriz=go.transform.worldToLocalMatrix*pele.transform.localToWorldMatrix;
            var mesh=new Mesh{name=nome};
            mesh.vertices=vertices.GetRange(primeiro,count).Select(p=>matriz.MultiplyPoint3x4(p)).ToArray();
            var slots=new List<Material>();
            var grupos=new List<int[]>();
            for(int i=0;i<faces.Length;i++)
            {
                var lista=faces[i];int inicio=lista.FindIndex(v=>v>=primeiro);
                if(inicio<0)continue;
                grupos.Add(lista.GetRange(inicio,lista.Count-inicio).Select(v=>v-primeiro).ToArray());
                lista.RemoveRange(inicio,lista.Count-inicio);slots.Add(materiais[i]);
            }
            mesh.subMeshCount=grupos.Count;
            for(int i=0;i<grupos.Count;i++)mesh.SetTriangles(grupos[i],i);
            mesh.boneWeights=pesos.GetRange(primeiro,count).ToArray();
            mesh.bindposes=pele.sharedMesh.bindposes.Select(p=>p*matriz.inverse).ToArray();
            mesh.RecalculateNormals();mesh.RecalculateBounds();paineis.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials=slots.ToArray();
            var tecido=go.AddComponent<PainelDeTecido>();
            tecido.Preparar(mesh,pele.bones,folga.GetRange(primeiro,count).ToArray(),colisores);
            tecidos.Add(tecido);
            vertices.RemoveRange(primeiro,count);pesos.RemoveRange(primeiro,count);folga.RemoveRange(primeiro,count);
        }
        public void ReporFisica(){foreach(var c in tecidos)if(c)c.Repor();}
        void OnDestroy()
        {
            if(pele && pele.sharedMesh==peleCoberta)pele.sharedMesh=peleOriginal;
            if(peleCoberta)Destroy(peleCoberta);
            foreach(var go in objetosFisicos)if(go)Destroy(go);
            foreach(var m in paineis)if(m)Destroy(m);
            if(malha)Destroy(malha);if(materiais!=null)foreach(var m in materiais)if(m)Destroy(m);
        }
    }
}


