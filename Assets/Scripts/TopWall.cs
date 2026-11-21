using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class TopWall : MonoBehaviour
{
    [SerializeField] private CircleObject crCircle;
    [SerializeField] private float timingToDie;
    [HideInInspector]
    public UnityEvent<bool> gameOverEvent = new UnityEvent<bool>();
    private void OnEnable()
    {
        if (IngameController.instance.isActiveAndEnabled)
        {
        gameOverEvent = IngameController.instance.gameOverEvent;
        }
        gameOverEvent.AddListener(GameOverEvent);
    }
    private void OnDisable()
    {
        gameOverEvent.RemoveAllListeners();
    }
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("MergeCircle") && crCircle == null)
        {
            crCircle = collision.GetComponentInParent<CircleObject>();
        }
    }
    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.CompareTag("MergeCircle") && crCircle!=null)
        {
            //Debug.Log("MergeCircle touch topwall");
            StartCoroutine(GameOverCheck(crCircle));
        }
    }
    private void OnTriggerExit2D(Collider2D collision)
    {

        if (crCircle != null) crCircle = null;
    }
   
    IEnumerator GameOverCheck(CircleObject circle)
    {
        yield return new WaitForSeconds(1f);

        // 复活无敌期内不做死亡判定（否则刚复活就被这条判定打死）
        if (IngameController.instance != null && IngameController.instance.InReviveGrace)
        {
            yield break;
        }

        if (circle != null && circle.isActiveAndEnabled == true)
        {
            //Debug.Log("TRIGGER COLLIDER ");
            if (circle.GetCurrentState() == "GroundedState"
                && IngameController.instance.isGameOver == false
                    && circle.transform.position.y > transform.position.y -1f
                           &&circle.IsDropping == false
                            && circle != EndlessLevel.Instance.main)
            {
                //Debug.Log("TRIGGER GAME OVER");
                IngameController.instance.GameOver();
                gameObject.SetActive(false);
            }
            //else { yield break; }
        }
        else
        {
            // 参照物已经被回收/隐藏（例如复活时清场清掉了它），
            // 必须把引用置空，否则 OnTriggerEnter2D 永远不会再记录新的水果，
            // 顶墙从此彻底失去死亡判定。
            crCircle = null;
        }
    }

    /// <summary>
    /// 重置顶墙的检测状态。复活时调用：清场后旧的参照水果已被回收，
    /// 不复位这里会让死亡判定永久失效。
    /// </summary>
    public void ResetTrigger()
    {
        crCircle = null;
        StopAllCoroutines();
    }
    public void GameOverEvent(bool isGameOver)
    {
        if (isGameOver)
        {
            isGameOver = !isGameOver;
            DialogParam param = new();
             int score = IngameController.instance.Score;
            // 复活面板现在播的是插屏广告，这里用插屏可用性来决定
            // 「弹复活面板」还是「直接走失败结算面板」
            if (ZenSDK.instance.IsInterstitialReady())
            {
                EndlessLevel.Instance.FreezeCircleRev();
                DialogManager.Instance.ShowDialog(DialogIndex.ReviveDialog, param, () => {

                    Player.instance.canDrop = false;

                });
            }
            else
            {
                EndlessLevel.Instance.FreezeCircleDead();
                DialogManager.Instance.ShowDialog(DialogIndex.LoseDialog, param, () => {
                    Player.instance.canDrop = false;

                });
            }
            
        }
    }
}
    