import javax.swing.*;
import java.awt.*;
public class BridgeProbe {
    public static void main(String[] args) {
        SwingUtilities.invokeLater(() -> {
            JFrame f = new JFrame("JAB Bridge Probe");
            f.setDefaultCloseOperation(JFrame.EXIT_ON_CLOSE);
            JPanel p = new JPanel(new GridLayout(3,1,4,4));
            p.setBorder(BorderFactory.createEmptyBorder(16,16,16,16));
            p.add(new JLabel("JAB_PROBE_OK"));
            p.add(new JLabel("Ornek depo: %93 (CANLI DEGER DEGIL)"));
            p.add(new JLabel("Bu sadece yerel Java testi. Otomasyona baglanmaz."));
            f.setContentPane(p);
            f.pack(); f.setLocationByPlatform(true); f.setVisible(true);
            Timer close = new Timer(28000, e -> System.exit(0));
            close.setRepeats(false); close.start();
        });
    }
}
