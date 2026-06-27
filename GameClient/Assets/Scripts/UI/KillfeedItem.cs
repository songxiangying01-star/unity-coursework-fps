using System.Collections;
using UnityEngine;

public class KillfeedItem : MonoBehaviour
{
    TMPro.TextMeshProUGUI killfeedText;
    enum DeathSource
    {
        spade,
        bluePrint,
        mp5_smg, // thing to place blocks with
        sniperRifle,
        m249,
        rocketLauncher,
        doubleBarrel,
        c4,
        mgl,
        fallOutOfMap,
        fallDamage,
        wall
    }

    public void Awake()
    {
        killfeedText = GetComponentInChildren<TMPro.TextMeshProUGUI>();
        StartCoroutine(DestroyThisAfterAWhile());
    }

    public void Setup(string killerUsername, int weaponID, bool killedByHeadshot, string killedUsername)
    {
        string formatString = "{0} \u7528 {1} \u51fb\u5012\u4e86 {2}{3}";
        string weaponName = "";

        if (weaponID < ItemManager.lst.Count)
            weaponName = ItemManager.lst[weaponID].GetComponent<Item>().killfeedName;
        else
        {
            switch (weaponID)
            {
                case (int)DeathSource.fallOutOfMap:
                    weaponName = "\u5730\u56fe\u5916";
                    break;
                case (int)DeathSource.fallDamage:
                    weaponName = "\u6454\u843d";
                    break;
                case (int)DeathSource.wall:
                    weaponName = "\u5899\u4f53";
                    break;
            }
        }

        string headshotString = "";
        if (killedByHeadshot)
            headshotString = "\u7206\u5934 ";

        killfeedText.text = string.Format(formatString, killerUsername, weaponName, headshotString, killedUsername);
    }

    IEnumerator DestroyThisAfterAWhile()
    {
        yield return new WaitForSecondsRealtime(6f);
        Destroy(gameObject);
    }
}
