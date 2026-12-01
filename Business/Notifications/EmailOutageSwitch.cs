namespace FindIt.Business.Notifications
{
    // A switch for the QAS5 demonstration: while it is on, every email sender answers
    // TemporaryFailure, exactly like an email service that does not respond.
    public class EmailOutageSwitch
    {
        private volatile bool _isOn;

        public bool IsOn => _isOn;

        public void Set(bool isOn)
        {
            _isOn = isOn;
        }
    }
}
