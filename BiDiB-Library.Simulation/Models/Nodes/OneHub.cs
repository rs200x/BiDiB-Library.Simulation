
using org.bidib.Net.Core;
using org.bidib.Net.Core.Models.Messages.Input;

namespace org.bidib.Net.Simulation.Models.Nodes;

public class OneHub : SimulationNode
{
    protected override void OnHandleMessage(BiDiBInputMessage message)
    {
        base.OnHandleMessage(message);

        if (message == null || AddResponse == null)
        {
            return;
        }
            
        switch (message.MessageType)
        {
            case BiDiBMessage.MSG_SYS_ENABLE:
            case BiDiBMessage.MSG_SYS_DISABLE:
            {
                ForwardToChildren(message);
                break;
            }

            case BiDiBMessage.MSG_BOOST_ON:
            case BiDiBMessage.MSG_BOOST_OFF:
            {
                if (message.MessageParameters[0] == 0)
                {
                    ForwardToChildren(message);
                }
                break;
            }
            default:
                break;
        }
    }
}