using System;
using UnityEngine;
namespace Clareira {
[Serializable] public class ReedHarvest {public string id;public long ready;}
public sealed class FiberReeds:MonoBehaviour {
    public string id;
    public bool Ready(Settlement world){
        var harvest=world.State.reeds.Find(x=>x.id==id);
        return harvest==null || harvest.ready<=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }
}
}