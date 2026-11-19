// Forward the container's localhost:3000/5000 to the host so the app sees a localhost origin
// (Next dev serves its scripts to localhost only, and media URLs point at localhost:5000).
import net from 'node:net';
export async function forwardPorts(ports = [3000, 5000], host = 'host.docker.internal') {
  await Promise.all(ports.map((port) => new Promise((resolve) => {
    net.createServer((c) => { const u = net.connect(port, host); c.pipe(u).pipe(c); u.on('error', () => c.destroy()); c.on('error', () => u.destroy()); })
      .listen(port, '127.0.0.1', resolve);
  })));
}
