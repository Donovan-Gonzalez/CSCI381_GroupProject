using System;
using UnityEngine;

public enum SoundCue
{
    Swing, Arrow, Gunshot, Magic, Impact, Hurt, Defeat, Dodge, Blink,
    Power, Charge, Crash, Blast, RoomClear, Reward, GameOver,
    SwordSwing, AxeSwing, StaffCast, TomeCast,
    BruteBash, ArcherShot, MageOrb, SkeletonSwipe, ChargerGore, ChargerRush, ChargerWall,
    SlimeBump, MiniSlimeBump, ImpFireball, NecroSummon, NecroBolt, ShieldOrcBash,
    GoblinFuse, GoblinThrow, GoblinExplosion,
    WardenSwipe, WardenGather, WardenRing,
    WarchiefSwipe, WarchiefRush, WarchiefWall, WarchiefSlam, WarchiefCry,
    LichTouch, LichSpikes, LichRaise, LichGraveWarning, LichGraveBurst, LichPhaseBolts
}

// Short 2D cues share one source and are limited per cue so swarms and volleys stay readable.
[RequireComponent(typeof(AudioSource))]
public sealed class GameSfx : MonoBehaviour
{
    static GameSfx instance;
    AudioSource source;
    AudioClip[] clips;
    double[] nextPlay;

    void Awake()
    {
        instance = this;
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0.72f;

        string[] names = Enum.GetNames(typeof(SoundCue));
        clips = new AudioClip[names.Length];
        nextPlay = new double[names.Length];
        for (int i = 0; i < names.Length; i++)
            clips[i] = Resources.Load<AudioClip>("Sfx/" + names[i]);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public static void Play(SoundCue cue)
    {
        if (instance == null) return;
        int i = (int)cue;
        double now = Time.unscaledTimeAsDouble;
        if (now < instance.nextPlay[i] || instance.clips[i] == null) return;
        instance.nextPlay[i] = now + 0.09;
        instance.source.PlayOneShot(instance.clips[i]);
    }
}
