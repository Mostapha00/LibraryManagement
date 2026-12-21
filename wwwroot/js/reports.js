const report = JSON.parse(document.querySelector('#report').textContent);
const dates = report.from.slice(0,10) + ' to ' + report.to.slice(0,10);
const months = report.sections['Monthly borrowing'];
const canvasChart = document.querySelector('#chart');
if (canvasChart) new Chart(canvasChart, {
    type:'bar',
    data:{labels:Object.keys(months),datasets:[{label:'Loans',data:Object.values(months),backgroundColor:'#15977d',borderRadius:8,maxBarThickness:64}]},
    options:{maintainAspectRatio:false,scales:{y:{beginAtZero:true,ticks:{precision:0}}},plugins:{legend:{display:false}}}
});
const rows = Object.entries(report.sections).flatMap(([section, values]) =>
    Object.entries(values).map(([label, value]) => [section, label, String(value)]));
function quote(value) {
    const safe = /^[\s]*[=+@-]/.test(value) ? "'" + value : value;
    return '"' + safe.replaceAll('"','""') + '"';
}
document.querySelector('#csv').onclick = () => {
    const data = [['Period','Section','Metric','Value'],...rows.map(row => [dates,...row])]
        .map(row => row.map(quote).join(',')).join('\r\n');
    const link = document.createElement('a');
    link.href = URL.createObjectURL(new Blob(['\uFEFF',data], {type:'text/csv;charset=utf-8'}));
    link.download = 'LIBRA-' + dates + '.csv';
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 5000);
};
document.querySelector('#pdf').onclick = () => {
    pdfMake.createPdf({content:[
        {text:'LIBRA    /    Library activity',fontSize:22,bold:true,color:'#102840'},
        {text:dates,margin:[0,10,0,20]},
        {table:{headerRows:1,widths:[130,'*',44],body:[['Section','Metric','Value'],...rows]},layout:'lightHorizontalLines'}
    ]}).download('LIBRA-' + dates + '.pdf');
};
