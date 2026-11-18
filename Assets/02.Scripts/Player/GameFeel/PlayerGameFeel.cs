using UnityEngine;

[RequireComponent(typeof(PlayerSlashVfx))]
public class PlayerGameFeel : MonoBehaviour
{
    private PlayerSlashVfx _playerSlashVfx;

    private void Awake()
    {
        _playerSlashVfx = GetComponent<PlayerSlashVfx>();
    }

    public void PlaySlash(int slashIndex, bool isDualBlade)
    {
        _playerSlashVfx.Play(slashIndex, isDualBlade);
    }
}
