using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;

public class Audio : MonoBehaviour
{
    public AudioClip parkourRound;
    public AudioClip buildRound;

    //All sound effects are added and preloaded here. There is a list of sound effect IDs that correspond to this array number.
    public AudioClip[] buildSFX;
    public AudioClip[] playerSFX;
    public AudioClip[] itemSFX;
    public AudioClip[] gameSFX;
    
    #region Enum Definitions

    public enum MusicType
    {
        ParkourRound,
        BuildRound
    }
    public enum PlayerSoundEffect
    {
        Jump,
        Land,
        Grunt,
        Shove,
        Die,
        Step
    }
    #endregion
    
    public AudioSource currentSource;
    public AudioSource incomingSource;    
    public AudioSource generalSFXSource;
    private float fadeDurationInSeconds = 0.35f;
    private float maximumVolume = 0.8f;

    public void PlayBuildSoundEffect(int audioID)
    {
        AudioClip clipToPlay = buildSFX[audioID];
        generalSFXSource.PlayOneShot(clipToPlay);
    }
    
    public void PlayGameSoundEffect(int audioID)
    {
        AudioClip clipToPlay = gameSFX[audioID];
        generalSFXSource.PlayOneShot(clipToPlay);
    }
    
    /// <summary>
    /// Instead of AudioIDs, this method uses an enum because almost every player sound has variations that are randomly picked.
    /// </summary>
    /// <param name="player"></param>
    /// <param name="soundEffectType"></param>
    public void PlayPlayerSoundEffect(PlayerController player, PlayerSoundEffect soundEffectType)
    {
        AudioSource source = player.GetComponent<AudioSource>();
        
        if (soundEffectType == PlayerSoundEffect.Step)
        {
            source.pitch = Random.Range(0.9f, 1.1f);
        }
        else
        {
            source.pitch = 1f;
        }
        
        source.PlayOneShot(RandomPlayerClip(soundEffectType));
    }

    public AudioClip RandomPlayerClip(PlayerSoundEffect soundEffectType)
    {
        int clipID = 0;
        
        switch (soundEffectType)
        {
            case PlayerSoundEffect.Grunt:
                clipID = GetRandomInt(0, 2);
                break;
            case PlayerSoundEffect.Jump:
                clipID = GetRandomInt(3, 6);
                break;
            case PlayerSoundEffect.Land:
                clipID = GetRandomInt(7, 9);
                break;
            case PlayerSoundEffect.Shove:
                clipID = GetRandomInt(10, 11);
                break;
            case PlayerSoundEffect.Die:
                clipID = 12;
                break;
            case PlayerSoundEffect.Step:
                clipID = 13;
                break;
        }

        return playerSFX[clipID];
    }

    /// <summary>
    /// Use this to enter the range of random clips. For example, if grunt has SoundIDs 4-8, then this method should input 4 and 8 for first and last clipID.
    /// </summary>
    /// <param name="firstClipID"></param>
    /// <param name="lastClipID"></param>
    /// <returns></returns>
    private int GetRandomInt(int firstClipID, int lastClipID)
    {
        return Random.Range(firstClipID, lastClipID + 1);
    }
    
    public void PlayMusic(MusicType musicType)
    {
        switch (musicType)
        {
            case MusicType.ParkourRound:
                ParkourMusic();
                break;
            case MusicType.BuildRound:
                BuildMusic();
                break;
        }
    }
    
    private void ParkourMusic()
    {
        if (currentSource.clip == null)
        {
            currentSource.clip = parkourRound;
            currentSource.volume = maximumVolume;
            currentSource.Play();
            return;
        }

        if (currentSource.clip == parkourRound)
            return;

        StartCoroutine(CrossFade(parkourRound));
    }

    private void BuildMusic()
    {
        if (currentSource.clip == null)
        {
            currentSource.clip = buildRound;
            currentSource.Play();
            return;
        }

        if (currentSource.clip == buildRound)
            return;

        StartCoroutine(CrossFade(buildRound));
    }
    
    public IEnumerator CrossFade(AudioClip newClip)
    {
        incomingSource.clip = newClip;
        incomingSource.volume = 0f;
        incomingSource.Play();

        float outgoingVolume = currentSource.volume;
        float elapsedTimeInSeconds = 0f;

        while (elapsedTimeInSeconds < fadeDurationInSeconds)
        {
            elapsedTimeInSeconds += Time.deltaTime;
            float percentTime = Mathf.Clamp01(
                elapsedTimeInSeconds / fadeDurationInSeconds);

            currentSource.volume = Mathf.Lerp(outgoingVolume, 0f, percentTime);
            incomingSource.volume = Mathf.Lerp(0f, maximumVolume, percentTime);

            yield return null;
        }

        currentSource.Stop();
        currentSource.volume = 0f;
        incomingSource.volume = maximumVolume;

        (currentSource, incomingSource) = (incomingSource, currentSource);
    }
}
