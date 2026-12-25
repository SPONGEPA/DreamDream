using Script.Dreamer;

namespace Script.IManager
{
    public class DreamerSystem : IGameSystem
    {
        private DreamerAI _dreamer;
        public DreamerSystem(DreamDreamGame DDGame) : base(DDGame)
        {
        }

        public void GetDreamer()
        {
            _dreamer = DreamDreamGame.Instance.GetDreamer();
        }

        public void SetDreamer(DreamerAI dreamerAI)
        {
            _dreamer = dreamerAI;
        }
        
        public float GetSan()
        {
            if (_dreamer != null)
            {
                return _dreamer.GetSan();
            }

            return 0;
        }
        
        public float GetCurrentSan()
        {
            if (_dreamer == null)
            {
                return 0;
            }
            return _dreamer.GetCurrentSan();
        }

        public void SetCurrentSan(float san)
        {
            if (_dreamer == null)
            {
                return;
            }
            _dreamer.SetCurrentSan(san);
        }
        
        //public int GetFavor()
        //{
        //    return _dreamer.GetFavor();
        //}
    }
}