using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class Boss : MonoBehaviour
{
    [Header("기본 스탯 (최대 체력 100)")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth;

    [Header("타겟 플레이어 및 조준 높이")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private float playerAimHeight = 0.5f;

    [Header("타격음 설정 (비워두면 AudioManager 기본 타격음 사용)")]
    [SerializeField] private AudioClip hitSoundClip;

    [Header("보스 스킬 효과음 (각 스킬별 AudioClip 연결)")]
    [SerializeField] private AudioClip orbSfxClip;
    [SerializeField] private AudioClip giantOrbSfxClip;
    [SerializeField] private AudioClip minionSfxClip;
    [SerializeField] private AudioClip laserSfxClip;
    [SerializeField] private AudioClip teleportSfxClip;
    [SerializeField] private AudioClip phase2SfxClip;
    [SerializeField] private AudioClip dieSfxClip;

    [Header("스킬 프리팹 (1페이즈 / 공용)")]
    [SerializeField] private GameObject minionPrefab;
    [SerializeField] private GameObject orbPrefab;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float extraSpawnHeight = 2.5f;

    [Header("스킬 프리팹 (2페이즈 전용)")]
    [SerializeField] private GameObject laserWarningPrefab;
    [SerializeField] private GameObject laserPrefab;
    [SerializeField] private GameObject giantOrbPrefab;
    [SerializeField] private GameObject teleportWarningPrefab;

    [Header("2페이즈 및 이펙트 설정")]
    [SerializeField] private GameObject phase2EnterEffect;
    [SerializeField] private GameObject phase2AuraEffect;
    [SerializeField] private float phase2DamageBonus = 10f;

    [Header("UI 연결")]
    [SerializeField] private Slider healthSlider;

    [Header("벽 끼임 방지")]
    [SerializeField] private LayerMask wallLayerMask;
    [SerializeField] private float wallPadding = 0.7f;

    [Header("엔딩 씬 전환 (선택, 비워두면 자동 탐색)")]
    [SerializeField] private BossEndingTrigger endingTrigger;

    private float damageMultiplier = 1.0f;
    private bool isStunned = false;
    private bool isPhase2 = false;
    private bool isDead = false;

    private float minionSkillTimer = 0f;
    private float orbSkillTimer = 0f;
    private float phase2SkillTimer = 0f;
    private int orbCastCount = 0;

    [Header("스킬 쿨타임(초)")]
    [SerializeField] private float minionRespawnDelay = 15f;
    [SerializeField] private float orbSkillCooldown = 4f;
    [SerializeField] private float phase2SpecialCooldown = 6f;

    private bool activeMinionsExist = false;
    private Coroutine stunCoroutine;
    private Coroutine debuffCoroutine;

    private void Start()
    {
        currentHealth = maxHealth;
        isDead = false;
        UpdateUI();

        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        if (endingTrigger == null)
        {
            endingTrigger = FindFirstObjectByType<BossEndingTrigger>();
        }

        if (phase2AuraEffect != null) phase2AuraEffect.SetActive(false);
    }

    private void Update()
    {
        if (isDead) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
        {
            TakeDamage(10f);
        }

        if (currentHealth <= 0 || isStunned) return;

        orbSkillTimer += Time.deltaTime;
        if (orbSkillTimer >= orbSkillCooldown)
        {
            orbCastCount++;

            if (isPhase2 && orbCastCount % 3 == 0)
            {
                CastGiantOrbSkill();
            }
            else
            {
                CastOrbSkill();
            }

            orbSkillTimer = 0f;
        }

        if (!activeMinionsExist)
        {
            minionSkillTimer += Time.deltaTime;
            if (minionSkillTimer >= minionRespawnDelay)
            {
                CastMinionSkill();
                minionSkillTimer = 0f;
            }
        }

        if (isPhase2)
        {
            phase2SkillTimer += Time.deltaTime;
            if (phase2SkillTimer >= phase2SpecialCooldown)
            {
                if (Random.value > 0.5f)
                {
                    CastLaserSkill();
                }
                else
                {
                    StartCoroutine(TeleportAttackRoutine());
                }
                phase2SkillTimer = 0f;
            }
        }
    }

    private void FacePlayer()
    {
        if (playerTransform == null) return;

        Vector3 lookTarget = new Vector3(playerTransform.position.x, transform.position.y, playerTransform.position.z);
        Vector3 direction = lookTarget - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(-direction);
        }
    }

    private void PlaySkillSound(AudioClip clip)
    {
        if (clip == null || AudioManager.Instance == null) return;
        AudioManager.Instance.PlaySFX(clip);
    }

    private Vector3 GetSpawnPosition(float fallbackUpOffset)
    {
        if (spawnPoint != null)
        {
            return spawnPoint.position;
        }
        return transform.position + Vector3.up * fallbackUpOffset;
    }

    private Vector3 GetPlayerAimPoint()
    {
        return playerTransform.position + Vector3.up * playerAimHeight;
    }

    private void CastOrbSkill()
    {
        if (orbPrefab == null || isDead) return;
        CheckPlayer();
        if (playerTransform == null) return;

        FacePlayer();
        PlaySkillSound(orbSfxClip);

        Vector3 spawnPos = GetSpawnPosition(extraSpawnHeight);
        Vector3 targetPos = GetPlayerAimPoint();
        Vector3 dir = (targetPos - spawnPos).normalized;
        if (dir == Vector3.zero) dir = transform.forward;

        GameObject orbObj = Instantiate(orbPrefab, spawnPos, Quaternion.LookRotation(dir));

        if (orbObj.TryGetComponent<Rigidbody>(out var rb))
        {
            rb.useGravity = false;
            rb.linearVelocity = dir * 15f;
        }

        if (orbObj.TryGetComponent<LichOrb>(out var orb))
        {
            orb.Init(dir, isPhase2 ? phase2DamageBonus : 0f, false);
        }
    }

    private void CastGiantOrbSkill()
    {
        if (giantOrbPrefab == null || isDead) return;
        CheckPlayer();
        if (playerTransform == null) return;

        FacePlayer();
        PlaySkillSound(giantOrbSfxClip);

        Vector3 spawnPos = GetSpawnPosition(extraSpawnHeight + 1f);
        Vector3 targetPos = GetPlayerAimPoint();

        GameObject giantOrb = Instantiate(giantOrbPrefab, spawnPos, Quaternion.identity);
        if (giantOrb.TryGetComponent<LichOrb>(out var orb))
        {
            orb.InitParabolaToTarget(targetPos, phase2DamageBonus + 15f);
        }
    }

    private void CastMinionSkill()
    {
        if (minionPrefab == null || isDead) return;
        CheckPlayer();
        if (playerTransform == null) return;

        FacePlayer();
        PlaySkillSound(minionSfxClip);

        Vector3 spawnPos = GetSpawnPosition(0f);
        activeMinionsExist = true;

        for (int i = 0; i < 3; i++)
        {
            Vector3 offset = new Vector3(Random.Range(-2f, 2f), 0, Random.Range(-2f, 2f));
            GameObject minionObj = Instantiate(minionPrefab, spawnPos + offset, Quaternion.identity);

            if (minionObj.TryGetComponent<LichMinion>(out var minion))
            {
                minion.Init(playerTransform, isPhase2 ? phase2DamageBonus : 0f);
            }
        }

        StartCoroutine(CheckMinionsAliveRoutine());
    }

    private IEnumerator CheckMinionsAliveRoutine()
    {
        while (!isDead)
        {
            yield return new WaitForSeconds(1.5f);
            if (isDead) yield break;

            if (GameObject.FindGameObjectsWithTag("Minion").Length == 0)
            {
                minionSkillTimer = 0f;
                activeMinionsExist = false;
                break;
            }
        }
    }

    private void CastLaserSkill()
    {
        if (laserWarningPrefab == null || laserPrefab == null || isDead) return;
        CheckPlayer();
        if (playerTransform == null) return;

        FacePlayer();
        PlaySkillSound(laserSfxClip);

        Vector3 spawnPos = GetSpawnPosition(extraSpawnHeight);
        Vector3 targetPos = GetPlayerAimPoint();
        Vector3 dir = (targetPos - spawnPos).normalized;
        if (dir == Vector3.zero) dir = transform.forward;

        float laserHalfLength = 75f;
        Vector3 adjustedSpawnPos = spawnPos + (dir * laserHalfLength);

        GameObject warningObj = Instantiate(laserWarningPrefab, adjustedSpawnPos, Quaternion.LookRotation(dir));
        if (warningObj.TryGetComponent<LaserWarningLine>(out var warningLine))
        {
            warningLine.Init(laserPrefab, phase2DamageBonus);
        }
    }

    private IEnumerator TeleportAttackRoutine()
    {
        if (isDead) yield break;
        CheckPlayer();
        if (playerTransform == null) yield break;

        FacePlayer();
        PlaySkillSound(teleportSfxClip);

        Vector3 originPos = playerTransform.position;
        Vector3 randomOffset = new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
        Vector3 safePos = GetSafeTeleportPosition(originPos, randomOffset);
        safePos.y = originPos.y;

        GameObject warningIndicator = null;
        if (teleportWarningPrefab != null)
        {
            Vector3 warningPos = new Vector3(safePos.x, originPos.y - 0.98f, safePos.z);
            warningIndicator = Instantiate(teleportWarningPrefab, warningPos, Quaternion.identity);
        }

        yield return new WaitForSeconds(1.5f);

        if (isDead)
        {
            if (warningIndicator != null) Destroy(warningIndicator);
            yield break;
        }

        if (warningIndicator != null)
        {
            Destroy(warningIndicator);
        }

        transform.position = safePos;
        FacePlayer();

        float meleeDamage = 25f + phase2DamageBonus;
        if (Vector3.Distance(transform.position, playerTransform.position) <= 3.5f)
        {
            PlayerHealth ph = playerTransform.GetComponentInParent<PlayerHealth>();
            if (ph != null) ph.TakeDamage(meleeDamage);
        }
    }

    private Vector3 GetSafeTeleportPosition(Vector3 playerPos, Vector3 offset)
    {
        float desiredDistance = offset.magnitude;
        if (desiredDistance <= 0.001f || wallLayerMask.value == 0)
        {
            return playerPos + offset;
        }

        Vector3 dir = offset.normalized;
        Vector3 rayStart = playerPos + Vector3.up * 0.5f;

        if (Physics.Raycast(rayStart, dir, out RaycastHit hit, desiredDistance + wallPadding, wallLayerMask, QueryTriggerInteraction.Ignore))
        {
            float clampedDistance = Mathf.Max(0f, hit.distance - wallPadding);
            return playerPos + dir * clampedDistance;
        }

        return playerPos + offset;
    }

    private void CheckPlayer()
    {
        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }
    }

    public void TakeDamage(float amount)
    {
        if (isDead) return;

        PlayHitSound();

        float finalDamage = amount * damageMultiplier;
        currentHealth -= finalDamage;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

        UpdateUI();

        if (!isPhase2 && (currentHealth / maxHealth) <= 0.5f)
        {
            EnterPhase2();
        }

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private void PlayHitSound()
    {
        if (AudioManager.Instance == null) return;

        if (hitSoundClip != null)
        {
            AudioManager.Instance.PlaySFX(hitSoundClip);
        }
        else
        {
            AudioManager.Instance.PlayBossHitSFX();
        }
    }

    private void EnterPhase2()
    {
        isPhase2 = true;
        Debug.Log("2페이즈 진입");

        PlaySkillSound(phase2SfxClip);

        Vector3 spawnPos = GetSpawnPosition(0f);

        if (phase2EnterEffect != null)
        {
            Instantiate(phase2EnterEffect, spawnPos, Quaternion.identity);
        }

        if (phase2AuraEffect != null)
        {
            phase2AuraEffect.SetActive(true);
        }
    }

    public void ApplyDamageMultiplierForDuration(float multiplier, float duration)
    {
        if (isDead) return;
        if (debuffCoroutine != null) StopCoroutine(debuffCoroutine);
        debuffCoroutine = StartCoroutine(DamageMultiplierRoutine(multiplier, duration));
    }

    private IEnumerator DamageMultiplierRoutine(float multiplier, float duration)
    {
        damageMultiplier = multiplier;
        yield return new WaitForSeconds(duration);
        damageMultiplier = 1.0f;
    }

    public void StunForDuration(float duration)
    {
        if (isDead) return;
        if (stunCoroutine != null) StopCoroutine(stunCoroutine);
        stunCoroutine = StartCoroutine(StunRoutine(duration));
    }

    private IEnumerator StunRoutine(float duration)
    {
        isStunned = true;
        yield return new WaitForSeconds(duration);
        isStunned = false;
    }

    private void UpdateUI()
    {
        if (healthSlider != null) healthSlider.value = currentHealth / maxHealth;
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        PlaySkillSound(dieSfxClip);
        StopAllCoroutines();

        if (endingTrigger == null)
        {
            endingTrigger = FindFirstObjectByType<BossEndingTrigger>();
        }

        if (endingTrigger != null)
        {
            endingTrigger.GoToEndingScene();
        }

        gameObject.SetActive(false);
    }
}