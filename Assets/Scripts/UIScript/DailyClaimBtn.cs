using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class DailyClaimBtn : MonoBehaviour
{
    public Button claim;
    public Button ads;
    private bool isClaimed;
    [HideInInspector] UnityEvent<bool> onClickClaim = new();
    [HideInInspector] UnityEvent<bool> onClickAds = new();

    private void OnEnable()
    {
        // 弹窗常驻，每次打开都会 OnEnable：先清再挂，避免点击一次重复发奖
        claim.onClick.RemoveListener(ClaimBtn);
        ads.onClick.RemoveListener(AdsBtn);
        claim.onClick.AddListener(ClaimBtn);
        ads.onClick.AddListener(AdsBtn);

    }
    private void OnDisable()
    {
        claim.onClick.RemoveListener(ClaimBtn);
        ads.onClick.RemoveListener(AdsBtn);
    }
    public void CheckButtonType()
    {
        Debug.Log("Check Button Type");
        if(isClaimed )
        {
            return;
        }
        else
        {
           claim.gameObject.SetActive(true);
        }
    }
    public void SetButtonEvent(UnityEvent<bool> claimEvent, UnityEvent<bool> adsEvent) 
     {
        this.onClickClaim = claimEvent;
        this.onClickAds = adsEvent;
    }

    public void ClaimBtn()
    {
        Debug.Log("Claim reward");
        onClickClaim?.Invoke(true);
    }
    public void AdsBtn()
    {
        Debug.Log("Ads Btn");
        onClickAds?.Invoke(true);
    }
}
