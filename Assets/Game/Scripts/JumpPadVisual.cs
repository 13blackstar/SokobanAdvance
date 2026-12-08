using UnityEngine;
using DG.Tweening;

public class JumpPadVisual : MonoBehaviour
{
    [Header("Model Parts")]
    public Transform topBoard;      
    public Transform[] bolts;       
    public Transform[] springs;     

    [Header("Bounce Settings (Đơn vị ô lưới Unity)")]
    public float pressDepth = 0.06f;    
    public float launchHeight = 0.38f;  

    private Vector3 boardStartLocalPos;
    private Vector3[] boltsStartLocalPos;
    private Vector3[] springsStartLocalPos;
    private Vector3[] springsStartLocalScale;
    private float[] springsWorldHeight;
    private bool[] springsPivotAtCenter;

    private Sequence bounceSeq;
    private float currentOffset;

    void Awake()
    {
        if (topBoard != null)
            boardStartLocalPos = topBoard.localPosition;

        if (bolts != null)
        {
            boltsStartLocalPos = new Vector3[bolts.Length];
            for (int i = 0; i < bolts.Length; i++)
            {
                if (bolts[i] != null)
                    boltsStartLocalPos[i] = bolts[i].localPosition;
            }
        }

        if (springs != null)
        {
            int count = springs.Length;
            springsStartLocalPos = new Vector3[count];
            springsStartLocalScale = new Vector3[count];
            springsWorldHeight = new float[count];
            springsPivotAtCenter = new bool[count];

            for (int i = 0; i < count; i++)
            {
                Transform sp = springs[i];
                if (sp == null) continue;

                springsStartLocalPos[i] = sp.localPosition;
                springsStartLocalScale[i] = sp.localScale;

                Renderer rend = sp.GetComponent<Renderer>();
                if (rend != null)
                {
                    springsWorldHeight[i] = Mathf.Max(0.01f, rend.bounds.size.y);
                    float distToCenter = Mathf.Abs(sp.position.y - rend.bounds.center.y);
                    float distToBottom = Mathf.Abs(sp.position.y - rend.bounds.min.y);
                    springsPivotAtCenter[i] = distToCenter < distToBottom;
                }
                else
                {
                    springsWorldHeight[i] = 0.15f;
                }
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.CompareTag("Box"))
        {
            PlayBounce();
        }
    }

    [ContextMenu("Test Bounce")]
    public void PlayBounce()
    {
        bounceSeq?.Kill();
        currentOffset = 0f;
        ApplyMechanicalOffset(0f);

        bounceSeq = DOTween.Sequence();
        bounceSeq.Append(DOTween.To(() => currentOffset, ApplyMechanicalOffset, -pressDepth, 0.06f).SetEase(Ease.OutQuad));
        bounceSeq.Append(DOTween.To(() => currentOffset, ApplyMechanicalOffset, launchHeight, 0.13f).SetEase(Ease.OutBack));
        bounceSeq.Append(DOTween.To(() => currentOffset, ApplyMechanicalOffset, 0f, 0.24f).SetEase(Ease.OutElastic));
    }

    private void ApplyMechanicalOffset(float offset)
    {
        currentOffset = offset;
        Vector3 worldDisplacement = transform.up * offset;

        if (topBoard != null && topBoard.parent != null)
        {
            topBoard.localPosition = boardStartLocalPos + topBoard.parent.InverseTransformVector(worldDisplacement);
        }

        if (bolts != null)
        {
            for (int i = 0; i < bolts.Length; i++)
            {
                if (bolts[i] == null || bolts[i].parent == null) continue;
                bolts[i].localPosition = boltsStartLocalPos[i] + bolts[i].parent.InverseTransformVector(worldDisplacement);
            }
        }

        if (springs != null)
        {
            for (int i = 0; i < springs.Length; i++)
            {
                Transform sp = springs[i];
                if (sp == null || sp.parent == null) continue;

                float baseHeight = springsWorldHeight[i];
                float targetHeight = Mathf.Max(baseHeight * 0.2f, baseHeight + offset);
                float scaleRatio = targetHeight / baseHeight;

                Vector3 s = springsStartLocalScale[i];
                s.z = springsStartLocalScale[i].z * scaleRatio;
                sp.localScale = s;

                if (springsPivotAtCenter[i])
                {
                    float actualDelta = targetHeight - baseHeight;
                    sp.localPosition = springsStartLocalPos[i] + sp.parent.InverseTransformVector(transform.up * (actualDelta * 0.5f));
                }
            }
        }
    }
}