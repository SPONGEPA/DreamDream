namespace Script.IManager
{
    public abstract class IGameSystem
    {
        protected DreamDreamGame m_DDGame = null;

        public IGameSystem(DreamDreamGame DDGame)
        {
            m_DDGame = DDGame;
        }
        
        public virtual void Initialize(){}
        public virtual void Release(){}
        public virtual void Update(){}
    }
}