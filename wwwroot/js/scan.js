const camera = document.querySelector('#camera');
const video = document.querySelector('video');
const canvas = document.createElement('canvas');
const ctx = canvas.getContext('2d', {willReadFrequently:true});
const feedback = document.querySelector('#feedback');
function stopCamera() {
    video.srcObject?.getTracks().forEach(track => track.stop());
    video.srcObject = null;
    video.hidden = true;
    camera.textContent = 'Start camera';
}
function readFrame() {
    if (!video.srcObject) return;
    const w = canvas.width = 640;
    const h = canvas.height = Math.round(w * video.videoHeight / video.videoWidth);
    ctx.drawImage(video, 0, 0, w, h);
    const code = jsQR(ctx.getImageData(0, 0, w, h).data, w, h)?.data;
    if (/^[BM]-[0-9]+$/.test(code)) {
        camera.form.elements[code.startsWith('B') ? 'book' : 'member'].value = code;
        feedback.textContent = 'Read ' + code;
        stopCamera();
    } else setTimeout(readFrame, 180);
}
camera.onclick = async () => {
    if (video.srcObject) return stopCamera();
    camera.disabled = true;
    try {
        video.srcObject = await navigator.mediaDevices.getUserMedia({video:{facingMode:'environment'}});
        video.hidden = false;
        await video.play();
        camera.textContent = 'Stop camera';
        readFrame();
    } catch {
        stopCamera();
        feedback.textContent = 'Camera unavailable. Type the codes below.';
    } finally { camera.disabled = false; }
};
window.addEventListener('pagehide', stopCamera);
