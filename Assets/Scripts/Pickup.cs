using UnityEngine;

public class Pickup : MonoBehaviour
{
    public enum PickupType { Boot, Shield, Cape, Spear, Helm, GoldBoot, GoldSpear, GoldShield, GoldHelm, Compass, Headband, Wristband, BlueCape, Fish }
    public PickupType pickupType;
}