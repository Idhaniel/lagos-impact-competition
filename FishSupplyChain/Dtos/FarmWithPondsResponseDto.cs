namespace FishSupplyChain.Dtos
{
    public class FarmWithPondsResponseDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Location { get; set; }
        public List<PondResponseDto> Ponds { get; set; } = new();
    }

    public class PondResponseDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Species { get; set; }
        public int NumberOfFish { get; set; }
    }

}
