using SamEngine;

namespace OnePunchGoose
{
    public class Environment
    {
        private static Environment m_Instance = new Environment();

        private Vector2 m_Gravity = new Vector2(0f, 0f);

        private Vector2 m_Wind = new Vector2(0f, 0f);

        public Vector2 Gravity
        {
            get
            {
                return m_Gravity;
            }
            set
            {
                m_Gravity = value;
            }
        }

        public Vector2 Wind
        {
            get
            {
                return m_Wind;
            }
            set
            {
                m_Wind = value;
            }
        }

        protected Environment()
        {
        }

        public static Environment getInstance()
        {
            return m_Instance;
        }
    }
}
