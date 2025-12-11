using FishSupplyChain.Enums;

namespace FishSupplyChain.Entities
{
    public class UserEntity
    {
        public int Id { get; set; }
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Password { get; set; }
        public string Email { get; set; }
        public bool IsVerified { get; set; }
        public FishSupplyChainRole Role { get; set; }
        public ICollection<FishFarmEntity> Farms { get; set; }
        public WalletEntity Wallet { get; set; }
    }
}
