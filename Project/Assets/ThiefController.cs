using UnityEngine;
using UnityEngine.AI;
using System.Collections;

public class ThiefController : MonoBehaviour
{
    private NavMeshAgent agent;
    private Animator anim;
    private Collider col;
    private Renderer[] renderers;

    // Lowered to 4 so he doesn't get stuck on the edges of small planes
    public float wanderRadius = 4f;
    public float floatSpeed = 3f;
    public float respawnTimer = 45f;

    private bool isCaught = false;
    private bool isHidden = false;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        anim = GetComponent<Animator>();
        col = GetComponent<Collider>();
        renderers = GetComponentsInChildren<Renderer>();

        PickNewRandomDestination();
    }

    void Update()
    {
        if (isHidden) return;

        if (isCaught)
        {
            transform.Translate(Vector3.up * floatSpeed * Time.deltaTime, Space.World);
            return;
        }

        // --- UPGRADED INSTANT CLICK DETECTOR ---
        if (Input.GetMouseButtonDown(0)) // 0 = Left Click
        {
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit))
            {
                // This checks if the thing you clicked has the Thief script on it OR if its parent does
                if (hit.collider.GetComponentInParent<ThiefController>() != null)
                {
                    CatchThief();
                }
            }
        }

        // Wandering logic
        if (!agent.pathPending && agent.remainingDistance < 0.5f)
        {
            PickNewRandomDestination();
        }

        if (anim != null && agent != null)
        {
            anim.SetFloat("Speed", agent.velocity.magnitude);
        }
    }

    void CatchThief()
    {
        if (isCaught || isHidden) return;

        isCaught = true;
        if (agent != null) agent.enabled = false;
        if (col != null) col.enabled = false;

        StartCoroutine(FloatAndDisappear());
    }

    void PickNewRandomDestination()
    {
        Vector3 randomDir = Random.insideUnitSphere * wanderRadius;
        randomDir += transform.position;

        NavMeshHit hit;
        if (NavMesh.SamplePosition(randomDir, out hit, wanderRadius, 1))
        {
            agent.SetDestination(hit.position);
        }
    }

    IEnumerator FloatAndDisappear()
    {
        yield return new WaitForSeconds(2f);

        isHidden = true;
        isCaught = false;
        foreach (Renderer r in renderers) r.enabled = false;

        yield return new WaitForSeconds(respawnTimer);

        Vector3 randomDir = Random.insideUnitSphere * wanderRadius;
        NavMeshHit hit;
        if (NavMesh.SamplePosition(randomDir, out hit, wanderRadius, 1))
        {
            transform.position = hit.position;
        }

        foreach (Renderer r in renderers) r.enabled = true;
        if (agent != null) agent.enabled = true;
        if (col != null) col.enabled = true;

        isHidden = false;
        PickNewRandomDestination();
    }
}