using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting.FullSerializer;
using UnityEngine;

public class ReviveDialog : BaseDialog
{
    [SerializeField] private ReviveDialogParam param;
    [SerializeField] private Camera boxCamera;
    public override void Setup(DialogParam dialogParam)
    {
        base.Setup(dialogParam);
    }
    public override void OnStartShowDialog()
    {
        base.OnStartShowDialog();
        //score_lb.text = "Score: " + IngameController.instance.Score.ToString();
        EndlessLevel.Instance.SetActiveMainCircle(false);
        IngameController.instance.isPause = true;
        Player.instance.canDrop = false;
    }
    public override void OnEndShowDialog()
    {
        base.OnEndShowDialog();
    }
    public override void OnStartHideDialog()
    {
        base.OnEndHideDialog();
    }
    public override void OnEndHideDialog()
    {
        base.OnEndHideDialog();
        EndlessLevel.Instance.SetLife = 0;
    }
    public void RefuseBtn()
    {
        SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);
        DialogManager.Instance.HideDialog(dialogIndex, () =>
        {
            IngameController.instance.isGameOver = false;
            EndlessLevel.Instance.Clear();
            Destroy(EndlessLevel.Instance.gameObject);
            DialogManager.Instance.HideDialog(dialogIndex);
            IngameController.instance.SetIngameObjectActive(false);
            ZenSDK.instance.ShowFullScreen();
            LoadSceneManager.instance.LoadSceneByName("Buffer", () =>
            {
                DialogManager.Instance.ShowDialog(DialogIndex.LabelChooseDialog, null, () =>
                {
                    IngameController.instance.isPause = false;
                });
            });
        });
    }

    /// <summary>
    /// 复活按钮：播放插屏广告 → 直接复活。
    ///
    /// 原来是激励视频（ShowVideoReward + isVideoDone 判断），现已按需求改成插屏。
    /// 插屏没有「看完 / 没看完」的回调，所以点了就播、播完就复活，不再做完成度校验。
    /// </summary>
    public void ReviveButton()
    {
        SoundManager.Instance.PlaySFX(SoundManager.SFX.UIClickSFX);

        ZenSDK.instance.ShowFullScreen();

        DialogManager.Instance.HideDialog(DialogIndex.ReviveDialog, () =>
        {
            // ① 复活即清场：清掉堆到死亡线附近的水果（约「上面一半」），并按等级给分。
            //    原来的实现只解冻不降高度，顶墙一重新启用就立刻再次判死。
            int removed = EndlessLevel.Instance.ReviveClearStack();

            // ② 复位顶墙的检测参照物：被清掉的水果若是它的判定依据，
            //    不复位会让顶墙之后再也不会判定死亡。
            WallScript.Instance.GetTopWall().GetComponent<TopWall>()?.ResetTrigger();

            // ③ 2 秒无敌，覆盖清场特效与新水果下落的时间窗
            IngameController.instance.StartReviveGrace(2f);

            // ④ 恢复游戏状态
            Player.instance.canDrop = true;
            IngameController.instance.isGameOver = false;
            IngameController.instance.isPause = false;
            EndlessLevel.Instance.UnfreezeCircles();

            // ⑤ 关键修复：重绑「水果已掉落」事件 + 强制重建爪子上的水果。
            //    原来这里调的是 UsingChange()，它靠 DeSpawnOnBomb 里 0.2 秒的
            //    DOTween 回调去补下一颗水果。可是死亡时 IngameController.GameOver()
            //    把 player 隐藏了，再加上 main 早就被 SetActiveMainCircle(false) 隐藏，
            //    这条异步链一断，main 就永远停在「已回池的僵尸对象」上：
            //    抓手上没有水果、之后也再掉不出新的，整局卡死。
            //    这里改成同步重建，不依赖任何 tween 回调。
            EndlessLevel.Instance.RebindDropEvent();
            // 先把抓手恢复出来，再重建水果，保证 Spawn 状态取到的玩家位置是正确的
            if (IngameController.instance.player != null)
            {
                IngameController.instance.player.SetActive(true);
            }
            EndlessLevel.Instance.ForceResetMainCircle();
            if (Player.instance.LineRenderer != null)
            {
                Player.instance.LineRenderer.gameObject.SetActive(true);
            }

            CirclePool.instance.transform.localScale = Vector3.one;
            WallScript.Instance.transform.localScale = Vector3.one;

            // ⑥ 顶墙先关掉，timeSetTopWall 秒后由协程重新打开；
            //    此时水果堆已降到安全线以下，不会再立刻判死
            WallScript.Instance.SetTopWallActive(false);
            WallScript.Instance.TopWallCouroutine();
            EndlessLevel.Instance.SetActiveMainCircle(true);

            Debug.Log($"[复活] 完成，清场 {removed} 个水果");
        });
    }
}
