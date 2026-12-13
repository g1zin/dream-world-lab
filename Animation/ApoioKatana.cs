using UnityEngine;

namespace DW.Treino
{
    // Humanoid IK runs after the attack clip. The wrist target is derived from the grip
    // in metres so the same attachment also works on the other DW traveler proportions.
    public sealed class ApoioKatana : MonoBehaviour
    {
        Animator animador;
        Transform direita;
        Vector3 deslocamento;
        float peso;
        Transform origem;
        Quaternion armaNoPulso, ossoNoIK; bool calibrado;
        public void Orientar(Transform corpo) { origem=corpo; }
        public bool Ativo { get; set; }

        public void Configurar(Animator ator, Transform arma)
        {
            animador = ator;
            direita = ator.GetBoneTransform(HumanBodyBones.RightHand);
            armaNoPulso = Quaternion.Inverse(direita.rotation) * arma.rotation;
            var apoio = arma.position - arma.up * .075f;
            deslocamento = Quaternion.Inverse(direita.rotation) * (apoio - direita.position);
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (!animador || layerIndex != 0) return;
            var pulso = animador.GetIKPosition(AvatarIKGoal.RightHand);
            var rotacao = animador.GetIKRotation(AvatarIKGoal.RightHand);
            if(!calibrado)
            {
                ossoNoIK=Quaternion.Inverse(rotacao)*direita.rotation;
                calibrado=true;
            }
            var estado=animador.GetCurrentAnimatorStateInfo(0);
            if(animador.IsInTransition(0))
            {
                var prox=animador.GetNextAnimatorStateInfo(0);
                if(prox.IsName("Leve") || prox.IsName("Varredura")) estado=prox;
            }
            bool amplo=estado.IsName("Varredura");
            if(origem && (amplo || estado.IsName("Leve")))
            {
                float t=Mathf.Clamp01(estado.normalizedTime);
                float arco=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.78f,t));
                float pesoPunho=Mathf.SmoothStep(0,1,t/.20f)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,1,t)));
                var centro=origem.position+origem.forward*1.05f+Vector3.up*1.27f;
                var direcao=(centro-pulso).normalized;
                float lateral=amplo?Mathf.Lerp(60,-60,arco):Mathf.Lerp(-24,24,arco);
                direcao=Quaternion.AngleAxis(lateral,origem.up)*direcao;
                direcao=Quaternion.AngleAxis(amplo?0:Mathf.Lerp(-31,31,arco),origem.right)*direcao;
                // Swing the authored hand around the shortest arc; keep the clip's roll.
                var eixoAtual=rotacao*ossoNoIK*armaNoPulso*Vector3.up;
                var orientacao=Quaternion.FromToRotation(eixoAtual,direcao)*rotacao;
                animador.SetIKRotationWeight(AvatarIKGoal.RightHand,pesoPunho);
                animador.SetIKRotation(AvatarIKGoal.RightHand,orientacao);
                rotacao=Quaternion.Slerp(rotacao,orientacao,pesoPunho);
            }
            else animador.SetIKRotationWeight(AvatarIKGoal.RightHand,0);
            var destino = pulso + rotacao * ossoNoIK * deslocamento;
            var ombro = animador.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var cotovelo = animador.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var mao = animador.GetBoneTransform(HumanBodyBones.LeftHand);
            var alcance = Vector3.Distance(ombro.position, cotovelo.position) + Vector3.Distance(cotovelo.position, mao.position);
            var distancia = Vector3.Distance(ombro.position, destino);
                        var pertoDaMao = 1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.37f,Vector3.Distance(mao.position,destino)));
            var apoio = Ativo ? pertoDaMao*(1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(alcance*.85f,alcance*.97f,distancia))) : 0;
            peso = Mathf.MoveTowards(peso, apoio, Time.deltaTime * 10f);
            animador.SetIKPositionWeight(AvatarIKGoal.LeftHand, peso);
            animador.SetIKPosition(AvatarIKGoal.LeftHand, destino);
        }
    }
}




