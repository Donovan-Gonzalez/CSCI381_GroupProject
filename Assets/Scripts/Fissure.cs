using System.Collections.Generic;
using UnityEngine;

// Hammer Rock Spike (like Ornn's Q): a crack runs along the ground from the hero to just in front of
// the enemy. Enemies it passes take a little damage and are slowed; at the end a rock pillar bursts up,
// hitting and stunning what's around it, and stays as a wall that blocks enemy shots.
public class Fissure : MonoBehaviour
{
    const float Speed = 16f;
    const float Width = 0.5f;

    Vector2 from, to;
    float len, travelled, crackDamage, damage, stun, aoe, pillarLife, trailT;
    List<Attr> attrs;
    readonly HashSet<FoeController> crossed = new HashSet<FoeController>();

    public static void Spawn(Vector2 from, Vector2 to, float crackDamage, float damage, float stun, float aoe, float pillarLife, List<Attr> attrs)
    {
        GameObject go = new GameObject("Fissure");
        Fissure f = go.AddComponent<Fissure>();
        f.from = from;
        f.to = to;
        f.len = Vector2.Distance(from, to);
        f.crackDamage = crackDamage;
        f.damage = damage;
        f.stun = stun;
        f.aoe = aoe;
        f.pillarLife = pillarLife;
        f.attrs = attrs != null ? new List<Attr>(attrs) : new List<Attr>();
    }

    void Update()
    {
        if (RoomDirector.State != GState.Playing) return;
        float dt = Time.deltaTime;
        travelled = Mathf.Min(len, travelled + Speed * dt);
        Vector2 dir = len > 0.001f ? (to - from) / len : Vector2.right;
        Vector2 head = from + dir * travelled;

        // crack marks left behind on the ground
        trailT -= dt;
        if (trailT <= 0f)
        {
            trailT = 0.025f;
            Vector2 jitter = new Vector2(-dir.y, dir.x) * Random.Range(-0.12f, 0.12f);
            Sprite[] cracks = PixelFx.Frames(Fx.Crack);
            if (cracks != null)
            {
                // pixel cracks in the floor + dust thrown up along the way
                FadeSprite.Spawn(head + jitter, Vector2.one * Random.Range(0.9f, 1.3f), Color.white, 0.7f, cracks[Random.Range(0, cracks.Length)],
                                 Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + Random.Range(-30f, 30f), false);
                PixelFx.Dot(head + jitter, Random.insideUnitCircle * 0.8f, 1.2f, 0.45f, new Color(0.75f, 0.68f, 0.58f, 0.9f), new Color(0.5f, 0.45f, 0.4f, 0f), 0.14f, 0.05f);
            }
            else
                FadeSprite.Spawn(head + jitter, new Vector2(0.35f, 0.12f), new Color(0.35f, 0.27f, 0.2f, 0.9f), 0.6f, false,
                                 Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + Random.Range(-25f, 25f));
        }

        // enemies the crack has passed: small hit + slow
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead || crossed.Contains(foe)) continue;
            Vector2 rel = (Vector2)foe.transform.position - from;
            float along = Vector2.Dot(rel, dir);
            if (along < 0f || along > travelled) continue;
            if (Mathf.Abs(dir.x * rel.y - dir.y * rel.x) > Width + foe.radius) continue;
            crossed.Add(foe);
            foe.Damage(crackDamage, attrs);
            foe.Chill(1f);
        }

        if (travelled < len) return;

        // the pillar bursts up at the end
        foreach (FoeController foe in new List<FoeController>(FoeController.All))
        {
            if (foe == null || foe.IsDead) continue;
            if (Vector2.Distance(to, foe.transform.position) > aoe + foe.radius) continue;
            foe.Damage(damage, attrs);
            foe.Stun(stun);
        }
        if (PixelFx.Available)
        {
            if (attrs.Contains(Attr.Fire) || attrs.Contains(Attr.Frozen)) PixelFx.Burst(attrs, to, aoe, Color.white);   // flames / ice shatter
            if (!attrs.Contains(Attr.Void)) PixelFx.RockBurst(to, 10, 1f, attrs.Contains(Attr.Frozen));
        }
        else
            FadeSprite.Spawn(to, new Vector2(0.9f, 1.6f), new Color(0.75f, 0.62f, 0.45f, 0.9f), 0.2f, SpriteFactory.Spike, 90f, true);
        Destroy(gameObject);              // done first, so a problem in the pillar can never make the crack fire again
        enabled = false;
        RockPillar.Spawn(to, pillarLife, attrs);
    }
}