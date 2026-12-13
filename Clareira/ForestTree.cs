using UnityEngine;
namespace Clareira {
public class ForestTree : MonoBehaviour {
    public string stableId;
    public Transform crown;
    [System.NonSerialized] public int hits;
    public void Fell(){crown.gameObject.SetActive(false); GetComponent<Collider>().enabled=false;}
}
}
