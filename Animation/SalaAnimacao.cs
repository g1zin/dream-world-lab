using UnityEngine;
using UnityEngine.InputSystem;
using Clareira;

namespace DW.Treino
{
    public sealed class SalaAnimacao : MonoBehaviour
    {
        public Material materialBase;
        public Transform alvo;
        public Camera vista;
        public RuntimeAnimatorController movimentos;
        public GameObject katana, bainha;
        public GameObject modeloSamurai;
        public AnimationClip[] ataquesSamurai;
        Transform lamina;
        ApoioKatana apoio; int camadaPostura; float pesoPostura;
        Collider[] volumes;
        Renderer tronco;
        MaterialPropertyBlock brilho;
        float iluminadoAte, fimDaPassagem, inicioCombo; bool segundoPendente;
        bool original, conectado, golpe;
        public int Contatos { get; private set; }
        Vector3 anteriorBase, anteriorPonta;
        string leitura = "Pronto";
        public string viajante = "Elf_Female";
        public int cor = 1;
        Animator animador;
        CharacterController motor;
        float angulo = -128f, inclinacao = 15f, distancia = 3.15f, proximoCorte;
        static readonly int Corte = Animator.StringToHash("Base Layer.Corte");
        static readonly int Velocidade = Animator.StringToHash("Speed");
        static readonly Vector3 Inicio = new Vector3(0, .04f, -1.10f);

        void Start()
        {
            brilho = new MaterialPropertyBlock();
            motor = GetComponent<CharacterController>();
            var controlador = movimentos;
            var ator = modeloSamurai ? Instantiate(modeloSamurai, transform, false) : new FieldArt(materialBase).Traveler(viajante, cor, transform, controlador, tunicaLonga:false);
            animador = ator.GetComponent<Animator>();
            animador.runtimeAnimatorController = controlador;
            animador.applyRootMotion = false;
            animador.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (!modeloSamurai) { if(viajante=="Elf_Female") KimonoImportado.Vestir(animador,materialBase); else TrajeSamurai.Vestir(animador, materialBase); }
            animador.Rebind(); animador.Update(0);
            camadaPostura=animador.GetLayerIndex("Base dos golpes");
            var mao = animador.GetBoneTransform(HumanBodyBones.RightHand);
            lamina = Fixar(katana, mao, Quaternion.identity);
            var indicador=animador.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var minimo=animador.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            var polegar=animador.GetBoneTransform(HumanBodyBones.RightThumbIntermediate);
            var dedos=(indicador.position+minimo.position)*.5f;
            var eixo=(indicador.position-minimo.position).normalized;
            var palma=Vector3.Lerp(mao.position,dedos,.77f);
            var normal=Vector3.Cross(eixo,dedos-mao.position).normalized;
            if(Vector3.Dot(normal,polegar.position-palma)<0)normal=-normal;
            lamina.rotation=Quaternion.LookRotation(normal,eixo);
            lamina.position=palma+normal*.013f-eixo*.079f;
            var quadril = animador.GetBoneTransform(HumanBodyBones.Hips);
            var estojo = Fixar(bainha, quadril, Quaternion.identity);
            estojo.position = quadril.position - transform.right * .21f + transform.forward * .06f;
            estojo.rotation = Quaternion.LookRotation(transform.right, (-transform.forward - transform.up * .54f).normalized);
            apoio = ator.AddComponent<ApoioKatana>();
            apoio.Configurar(animador, lamina); apoio.Orientar(transform);
            volumes = alvo.GetComponentsInChildren<Collider>();
            tronco = alvo.Find("Tronco").GetComponent<Renderer>();
            Repor();
        }

        static Transform Fixar(GameObject prefab, Transform osso, Quaternion rotacao)
        {
            var t = Instantiate(prefab, osso, false).transform;
            t.localPosition = Vector3.zero; t.localRotation = rotacao;
            var escala = t.lossyScale;
            t.localScale = new Vector3(1/escala.x, 1/escala.y, 1/escala.z);
            return t;
        }

        public void Atacar(bool amplo)
        {
            if (Time.time < proximoCorte) return;
            string estado = amplo ? "Varredura" : original ? "Corte" : "Leve";
            animador.CrossFadeInFixedTime("Base Layer." + estado, original && !amplo ? .07f : .045f, 0, 0);
            proximoCorte = Time.time + (amplo ? .90f : original ? .41f : .71f);
            fimDaPassagem = Time.time + (amplo ? .58f : original ? .34f : .435f);
            inicioCombo=Time.time;
            segundoPendente=!amplo && !original;
            if(segundoPendente)proximoCorte=inicioCombo+1.24f;
            golpe = true; conectado = false; apoio.Ativo = amplo || !original;
            anteriorBase = Base(); anteriorPonta = Ponta();
            leitura = amplo ? "Varredura" : original ? "Corte anterior" : "Combo · corte 1";
        }

        public void AtacarSamurai(int indice)
        {
            if (Time.time < proximoCorte || ataquesSamurai == null || indice < 0 || indice >= ataquesSamurai.Length || !ataquesSamurai[indice]) return;
            float duracao = ataquesSamurai[indice].length;
            animador.CrossFadeInFixedTime("Base Layer.Samurai " + (indice+1), .07f, 0, 0);
            segundoPendente = false; golpe = true; conectado = false; apoio.Ativo = false;
            proximoCorte = Time.time + duracao + .1f; fimDaPassagem = Time.time + duracao * .85f;
            anteriorBase = Base(); anteriorPonta = Ponta(); leitura = "Katana · ataque " + (indice+1);
        }

        void Encadear()
        {
            if(!segundoPendente || Time.time-inicioCombo<.36f)return;
            segundoPendente=false;
            animador.CrossFadeInFixedTime("Base Layer.Varredura",.105f,0,.045f);
            conectado=false; anteriorBase=Base(); anteriorPonta=Ponta();
            fimDaPassagem=Time.time+.52f;leitura="Combo · corte 2";
        }

        Vector3 Base() => lamina.TransformPoint(new Vector3(0,.20f,0));
        Vector3 Ponta() => lamina.TransformPoint(new Vector3(.07f,.945f,0));

        bool Tocou(Vector3 a, Vector3 b)
        {
            var delta = b-a;
            if (delta.sqrMagnitude < .000001f) return false;
            var raio = new Ray(a,delta.normalized);
            foreach (var c in volumes)
                if (c.transform.name != "Base" && (c.Raycast(raio,out _,delta.magnitude) ||
                    (c.ClosestPoint(b)-b).sqrMagnitude < .000025f)) return true;
            return false;
        }

        void VerificarContato()
        {
            var a=Base(); var b=Ponta();
            // Sweep the segment between evaluated poses, including when the frame rate drops.
            if (golpe && !conectado && Time.time<=fimDaPassagem)
            {
                int passos=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(anteriorPonta,b)/.045f),1,32);
                for(int i=1;i<=passos;i++)
                {
                    float f=(float)i/passos;
                    if (!Tocou(Vector3.Lerp(anteriorBase,a,f), Vector3.Lerp(anteriorPonta,b,f))) continue;
                    conectado=true; Contatos++; iluminadoAte=Time.time+.13f; leitura+=" · contato";break;
                }
            }
            anteriorBase=a; anteriorPonta=b;
            if(Time.time>=proximoCorte){golpe=false;apoio.Ativo=false;}
            if(Time.time< iluminadoAte){brilho.SetColor("_BaseColor",new Color(1,.65f,.18f));tronco.SetPropertyBlock(brilho);}
            else if(tronco.HasPropertyBlock())tronco.SetPropertyBlock(null);
        }

        void Repor()
        {
            motor.enabled = false;
            transform.SetPositionAndRotation(Inicio, Quaternion.identity);
            motor.enabled = true;
            GetComponentInChildren<TrajeSamurai>()?.ReporFisica();
            GetComponentInChildren<KimonoImportado>()?.ReporFisica();
            angulo = -128f; inclinacao = 15f; distancia = 3.15f;
            animador.Play("Base Layer.Caminhada", 0, 0); animador.SetFloat(Velocidade, 0);
            Contatos=0; segundoPendente=false; proximoCorte = 0; golpe = false; apoio.Ativo = false; iluminadoAte=0; leitura="Pronto";
        }

        void Update()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            Encadear();
            pesoPostura=Mathf.MoveTowards(pesoPostura, golpe && apoio.Ativo ? .58f : 0f,Time.deltaTime*4f);
            if(camadaPostura>=0) animador.SetLayerWeight(camadaPostura,pesoPostura);
            if (k == null || m == null || !Application.isFocused) return;
            if (k.rKey.wasPressedThisFrame) { Repor(); return; }
            if (m.rightButton.isPressed)
            {
                Vector2 delta = m.delta.ReadValue();
                angulo += delta.x * .22f;
                inclinacao = Mathf.Clamp(inclinacao - delta.y * .18f, 4, 60);
            }
            distancia = Mathf.Clamp(distancia - Mathf.Sign(m.scroll.ReadValue().y) *
                (m.scroll.ReadValue().y == 0 ? 0 : .26f), 1.6f, 5f);
            var eixo = new Vector3((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), 0,
                (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            var passo = Quaternion.Euler(0, angulo, 0) * Vector3.ClampMagnitude(eixo, 1);
            if (golpe && Time.time < fimDaPassagem) passo = Vector3.zero;
            motor.Move((passo * 3.4f + Vector3.down * 2f) * Time.deltaTime);
            animador.SetFloat(Velocidade, passo.magnitude, .1f, Time.deltaTime);
            var frente = alvo.position - transform.position; frente.y = 0;
            if (frente.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(frente);
            if (k.tabKey.wasPressedThisFrame) original = !original;
            if (k.digit1Key.wasPressedThisFrame) AtacarSamurai(0);
            else if (k.digit2Key.wasPressedThisFrame) AtacarSamurai(1);
            else if (k.digit3Key.wasPressedThisFrame) AtacarSamurai(2);
            else if (m.leftButton.wasPressedThisFrame) Atacar(false);
            else if (k.eKey.wasPressedThisFrame) Atacar(true);
        }

        void LateUpdate()
        {
            if(lamina) VerificarContato();
            var foco = transform.position + Vector3.up * 1.05f;
            var saida = Quaternion.Euler(inclinacao, angulo, 0) * Vector3.back;
            float recuo = distancia;
            if (Physics.SphereCast(foco, .12f, saida, out var hit, distancia, 1 << 0,
                QueryTriggerInteraction.Ignore)) recuo = Mathf.Max(.18f, hit.distance - .06f);
            vista.transform.SetPositionAndRotation(foco + saida * recuo, Quaternion.LookRotation(-saida));
        }

        void OnGUI()
        {
            GUI.Box(new Rect(12,12,565,76), "TREINO   ·   " + (original ? "Comparação: corte anterior" : "Katana") + "   ·   " + leitura);
            GUI.Label(new Rect(25,36,545,22), "Clique: combo de 2 cortes     E: varredura     Tab: comparar corte     R: repor");
            GUI.Label(new Rect(25,58,545,22), "WASD: mover   Botão direito: orbitar   Roda: zoom   1–3: novos ataques");
        }
    }
}








