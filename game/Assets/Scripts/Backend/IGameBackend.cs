using System.Collections.Generic;
using System.Threading.Tasks;

namespace Bubba.Backend
{
    /// Everything the game asks of the server. Points and ownership only
    /// ever change through these calls, never by writing data directly.
    public interface IGameBackend
    {
        string Name { get; }
        Task SignInAsync();
        Task<PlayerProfile> LoadProfileAsync();
        Task<List<CatalogAbility>> LoadAbilityCatalogAsync();
        Task SetSelectedFighterAsync(string fighterId);
        Task<string> StartMatchAsync(string fighterId, string opponentId);
        Task<MatchReport> EndMatchAsync(string matchId, MatchResult result);
        /// Returns the player's new points balance.
        Task<long> PurchaseAbilityAsync(string abilityId);
        Task EquipAbilitiesAsync(IList<string> abilityIds);
        /// Saves the equipped weapons, at most one per fighter.
        Task EquipWeaponsAsync(IList<string> weaponIds);
        /// Username and password accounts, so progress follows the player to other devices.
        bool SupportsAccounts { get; }
        /// Shows the sign-in / create-account box. Returns the profile afterwards.
        Task<PlayerProfile> OpenAccountAsync();
        /// Signs out and goes back to a fresh guest. Returns the guest's profile.
        Task<PlayerProfile> SignOutAsync();
        /// The owner's account only: unlocks these items for free.
        Task<PlayerProfile> GrantAllAsync(IList<string> itemIds);
        /// Saves a trophy the player has won (nothing happens if they already have it).
        Task<PlayerProfile> AwardTrophyAsync(string trophyId);
    }
}
