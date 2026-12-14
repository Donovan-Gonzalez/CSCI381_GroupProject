using UnityEngine;

// The Bomb Goblin's bomb (FoeController.UpdateGoblin throws it).
// It flies in an arc to where the hero stood when it was thrown (a shadow runs along the ground under it).
// A red circle marks the landing spot from the moment it is thrown and blinks faster once the bomb is down;
// after the fuse it explodes and hurts the hero if they are still inside the circle. Enemies are not hurt.
// Picture: Assets/Resources/Pixel/Extra/foe_goblinbomb.bytes (falls back to the hero's bomb sprite).
public class GoblinBomb : MonoBehaviour
{
    Vector2 from, to;
    float flight, fuse, radius, damage, t;
    FoeController owner;
    Transform bomb;
    SpriteRenderer shadow, mark;

    public static void Spawn(Vector2 from, Vector2 to, float flight, float fuse, float radius, float damage, FoeController owner)
    {
        GoblinBomb b = new GameObject("GoblinBomb").AddComponent<GoblinBomb>();
        b.transform.position = to;                     // the root sits on the landing spot; the bomb and its shadow travel to it
        b.from = from; b.to = to;
        b.flight = Mathf.Max(0.05f, flight); b.fuse = fuse;
        b.radius = radius; b.damage = damage; b.owner = owner;

        b.mark = SpriteFactory.Make("Mark", SpriteFactory.Circle, new Color(1f, 0.25f, 0.2f, 0.25f), Vector2.one * radius * 2f, 7, b.transform)
                              .GetComponent<SpriteRenderer>();
        b.shadow = SpriteFactory.Make("Shadow", SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.35f), new Vector2(0.45f, 0.2f), 8, b.transform)
                                .GetComponent<SpriteRenderer>();
        Sprite pic = ExtraFoes.Get("goblinbomb");
        b.bomb = SpriteFactory.Make("Bomb", pic != null ? pic : SpriteFactory.Bomb, Color.white, Vector2.one * (pic != null ? 0.55f : 0.5f), 17, b.transform).transform;
        b.Place(0f);
    }

    void Place(float p)
    {
        Vector2 ground = Vector2.Lerp(from, to, p);
        float h = Mathf.Sin(p * Mathf.PI) * (0.8f + 0.12f * Vector2.Distance(from, to));   // arc height
        shadow.transform.position = ground;
        shadow.transform.localScale = new Vector3(0.45f, 0.2f, 1f) * (1f - 0.4f * Mathf.Sin(p * Mathf.PI));
        bomb.position = ground + Vector2.up * h;
        bomb.rotation = Quaternion.Euler(0f, 0f, p < 1f ? -540f * p : 0f);
    }

    void Update()
    {
        GState s = RoomDirector.State;
        if (s == GState.Title || s == GState.WeaponPick || s == GState.Win || s == GState.Lose) { Destroy(gameObject); return; }   // the run is over
        if (s != GState.Playing) return;                                                                                       // paused
        t += Time.deltaTime;
        float p = Mathf.Clamp01(t / flight);
        Place(p);

        // the circle blinks while it flies, and faster once the bomb is down
        mark.color = new Color(1f, 0.25f, 0.2f, 0.18f + 0.3f * Mathf.Abs(Mathf.Sin(t * (p < 1f ? 8f : 20f))));
        if (Random.value < 0.6f)       // sparks from the lit fuse
            PixelFx.Dot((Vector2)bomb.position + Vector2.up * 0.22f, Random.insideUnitCircle * 0.25f, 0.5f, 0.25f,
                        new Color(1f, 0.85f, 0.35f), new Color(1f, 0.3f, 0.1f, 0f), 0.08f, 0.02f);
        if (t < flight + fuse) return;

        // boom
        GameSfx.Play(SoundCue.GoblinExplosion);
        if (ExtraFx.Play("boom", to, Vector2.one * radius * 1.6f, 0f, 18, false) == null) PixelFx.Embers(to, 12, radius);
        HeroController h = RoomDirector.Instance != null ? RoomDirector.Instance.Hero : null;
        if (h != null && Vector2.Distance(h.transform.position, to) < radius)
            h.Hit(damage, to, owner != null ? owner : null);         // (the goblin may be dead by now)
        Destroy(gameObject);
    }
}
