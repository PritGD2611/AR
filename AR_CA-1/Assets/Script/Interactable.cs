using System.Collections;
using UnityEngine;

public class Interactable : MonoBehaviour
{
    public Vector3 BaseScale { get; private set; }

    private LineRenderer ring;

    private void Awake()
    {
        BaseScale = transform.localScale;

        // Auto-add a collider so the object can be tapped
        if (GetComponentInChildren<Collider>() == null)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers) b.Encapsulate(r.bounds);

                Vector3 ls = transform.lossyScale;
                BoxCollider box = gameObject.AddComponent<BoxCollider>();
                box.center = transform.InverseTransformPoint(b.center);
                box.size = new Vector3(
                    b.size.x / Mathf.Max(0.0001f, ls.x),
                    b.size.y / Mathf.Max(0.0001f, ls.y),
                    b.size.z / Mathf.Max(0.0001f, ls.z));
            }
        }

        BuildRing();
    }

    private void BuildRing()
    {
        GameObject go = new GameObject("SelectionRing");
        go.transform.SetParent(transform, false);

        ring = go.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.widthMultiplier = 0.004f;

        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        ring.material = new Material(sh);
        ring.startColor = ring.endColor = new Color(1f, 0.4f, 0.7f);

        int n = 48;
        ring.positionCount = n;
        float radius = 0.08f / Mathf.Max(0.01f, transform.localScale.x);
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0.002f, Mathf.Sin(a) * radius));
        }
        ring.enabled = false;
    }

    public void SetSelected(bool selected)
    {
        if (ring != null) ring.enabled = selected;
        if (selected) StartCoroutine(Pop());
    }

    // Small "pop" animation as selection feedback
    private IEnumerator Pop()
    {
        Vector3 start = transform.localScale;
        Vector3 big = start * 1.12f;
        for (float t = 0f; t < 1f; t += Time.deltaTime * 8f)
        {
            transform.localScale = Vector3.Lerp(start, big, Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        transform.localScale = start;
    }
}